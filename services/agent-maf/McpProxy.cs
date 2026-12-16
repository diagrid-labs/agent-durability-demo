using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace BankCreditor.AgentMaf;

/// <summary>Calls MCP tools through Diagrid's MCP proxy, never the MCP server directly.</summary>
public static class McpProxy
{
    private static readonly string Url =
        $"{Env("DAPR_HTTP_ENDPOINT", "http://localhost:3500")}/v1.0/diagrid/mcp/{Env("MCP_SERVER_NAME", "bank-postgres-mcp")}";

    private static readonly HttpClient Http = new();

    // Opens a fresh session per call rather than sharing one across concurrent
    // workflow activities.
    public static async Task<JsonElement> CallToolAsync(string tool, Dictionary<string, object?> args)
    {
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(Url),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["dapr-api-token"] = Env("DAPR_API_TOKEN", "") },
        }, Http);
        await using var client = await McpClient.CreateAsync(transport);
        var result = await client.CallToolAsync(tool, args);

        var text = result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text;
        if (result.IsError == true || text is null)
            throw new InvalidOperationException($"MCP tool error: {tool} -> {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    private static string Env(string name, string fallback) => Environment.GetEnvironmentVariable(name) ?? fallback;
}
