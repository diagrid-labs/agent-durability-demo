using System.Text.Json;
using Microsoft.Extensions.AI;

namespace BankCreditor.AgentMaf;

/// <summary>
/// Deterministic stand-in for a chat model: keeps calling credit_next until the
/// account is done, or until this turn has made its share of the credits.
/// </summary>
public sealed class StubChatClient : IChatClient
{
    public const string AccountComplete = "account complete";
    private const string TurnComplete = "turn complete";

    // The Diagrid SDK stops an agent run after 20 model calls. 10 credits plus
    // the final answer is 11; BankCreditorWorkflow starts the next turn.
    private const int CreditsPerTurn = 10;

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => Task.FromResult(new ChatResponse(Decide([.. messages])));

    private static ChatMessage Decide(List<ChatMessage> messages)
    {
        // A failed call comes back as {"error": ...}: not done, so it's called again.
        var results = messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().ToList();
        if (results.LastOrDefault()?.Result is JsonElement { ValueKind: JsonValueKind.Object } last
            && last.TryGetProperty("done", out var done) && done.ValueKind == JsonValueKind.True)
            return new ChatMessage(ChatRole.Assistant, AccountComplete);

        if (results.Count >= CreditsPerTurn)
            return new ChatMessage(ChatRole.Assistant, TurnComplete);

        var task = JsonSerializer.Deserialize<CreditTask>(messages.First(m => m.Role == ChatRole.User).Text)!;
        return new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent(Guid.NewGuid().ToString("N"), "credit_next", new Dictionary<string, object?>
            {
                ["requester"] = $"agent-maf-{task.CustomerId:D3}",
                ["customer_id"] = task.CustomerId,
            }),
        ]);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("The durable agent runtime doesn't stream.");

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
