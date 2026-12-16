using System.Text.Json;
using System.Text.Json.Serialization;
using Dapr.Workflow;
using Diagrid.AI.Microsoft.AgentFramework.Runtime;

namespace BankCreditor.AgentMaf;

public sealed record CreditTask([property: JsonPropertyName("customer_id")] int CustomerId);

/// <summary>
/// One durable workflow per account. Each turn runs the agent as a child
/// workflow, where every model call and tool call is its own recorded step.
/// </summary>
public sealed class BankCreditorWorkflow : Workflow<CreditTask, string>
{
    // 100 credits need 11 turns; the rest is headroom for failed tool calls.
    private const int MaxTurns = 100;

    public override async Task<string> RunAsync(WorkflowContext context, CreditTask task)
    {
        var agent = context.GetAgent(BankCreditorAgent.Name);
        for (var turn = 0; turn < MaxTurns; turn++)
        {
            var response = await context.RunAgentAsync(agent, JsonSerializer.Serialize(task));
            if (response.Text == StubChatClient.AccountComplete)
                return response.Text;
        }

        throw new InvalidOperationException($"customer {task.CustomerId} not complete after {MaxTurns} turns");
    }
}
