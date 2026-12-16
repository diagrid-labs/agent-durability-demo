using System.ComponentModel;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace BankCreditor.AgentMaf;

/// <summary>The Microsoft Agent Framework agent and its one tool.</summary>
public static class BankCreditorAgent
{
    public const string Name = "bank-creditor";

    // Paces the demo so a run takes about 75s, which leaves time to inject chaos.
    private static readonly TimeSpan CreditPace = TimeSpan.FromSeconds(0.7);

    public static AIAgent Build()
    {
        if (string.Equals(Environment.GetEnvironmentVariable("STUB_LLM"), "false", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("STUB_LLM=false is not supported for this demo agent.");

        return new StubChatClient().AsAIAgent(
            name: Name,
            description: "Bank Creditor",
            instructions: "Credit a customer's account by $100, one dollar at a time.",
            tools: [AIFunctionFactory.Create(CreditNextAsync, "credit_next")]);
    }

    [Description("Claim and apply this customer's next $1 credit.")]
    private static async Task<JsonElement> CreditNextAsync(
        [Description("This account's stable identity, so a retry reclaims the same in-flight credit.")] string requester,
        [Description("The customer to credit.")] int customer_id)
    {
        try
        {
            return await McpProxy.CallToolAsync("credit_next", new Dictionary<string, object?>
            {
                ["requester"] = requester,
                ["customer_id"] = customer_id,
                ["pod"] = Environment.GetEnvironmentVariable("HOSTNAME") ?? "",
            });
        }
        catch (Exception e)
        {
            // Hand the error back as a result so the agent tries again.
            return JsonSerializer.SerializeToElement(new { error = e.Message });
        }
        finally
        {
            await Task.Delay(CreditPace);
        }
    }
}
