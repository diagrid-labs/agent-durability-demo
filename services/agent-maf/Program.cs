using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using BankCreditor.AgentMaf;
using Dapr.Workflow;
using Diagrid.AI.Microsoft.AgentFramework.Hosting;

// Die on the spot when the pod is killed. By default .NET keeps working through
// the 30s grace period, so the demo's pod failure would look like nothing happened.
using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, _ => Environment.Exit(143));

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddDaprAgents(registrations: options => options.RegisterWorkflow<BankCreditorWorkflow>())
    .WithAgent(_ => BankCreditorAgent.Build())
    .WithCatalyst();

var app = builder.Build();

// Called by the MCP server's replenisher, once per account. Any replica can
// serve it: Dapr decides which one runs the workflow.
app.MapPost("/schedule-one", async (ScheduleOneBody body, DaprWorkflowClient workflows) =>
{
    await workflows.ScheduleNewWorkflowAsync(
        nameof(BankCreditorWorkflow), body.InstanceId, new CreditTask(body.CustomerId));
    return new { ok = true, instance_id = body.InstanceId };
});

app.MapGet("/status/{instanceId}", async (string instanceId, DaprWorkflowClient workflows) =>
{
    var state = await workflows.GetWorkflowStateAsync(instanceId);
    return state is not { Exists: true }
        ? Results.NotFound()
        : Results.Ok(new
        {
            instance_id = instanceId,
            runtime_status = state.RuntimeStatus.ToString(),
            created_at = state.CreatedAt,
            last_updated_at = state.LastUpdatedAt,
            failure = state.FailureDetails?.ErrorMessage,
        });
});

app.MapPost("/agent/instances/{instanceId}/terminate", async (string instanceId, DaprWorkflowClient workflows) =>
{
    await workflows.TerminateWorkflowAsync(instanceId);
    return new { instance_id = instanceId, status = "terminated" };
});

app.MapPost("/agent/instances/{instanceId}/purge", async (string instanceId, DaprWorkflowClient workflows) =>
{
    await workflows.PurgeInstanceAsync(instanceId);
    return new { instance_id = instanceId, status = "purged" };
});

app.MapGet("/healthz", () => new { status = "ok" });

app.Run();

public sealed record ScheduleOneBody(
    [property: JsonPropertyName("instance_id")] string InstanceId,
    [property: JsonPropertyName("customer_id")] int CustomerId);
