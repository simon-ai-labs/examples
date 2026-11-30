using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace StatisticsServices.Samples.Services;

/// <summary>
/// Runs the business cases over MCP (Streamable HTTP). Every REST operation has a tool of the same name as its
/// <c>operationId</c>. How the request body is passed is read from the tool's input schema: as the argument
/// <c>request</c> where the tool has one, otherwise property by property (<c>list_released_surveys</c> takes
/// <c>credentials</c> directly). Path and query parameters become arguments of their own.
/// </summary>
public sealed class StatisticsMcpService(McpClient client, IReadOnlyDictionary<string, JsonElement> inputSchemas) : IStatisticsTransport, IAsyncDisposable
{
    public string Name => "mcp";

    public ValueTask DisposeAsync() => client.DisposeAsync();

    public static async Task<StatisticsMcpService> ConnectAsync(Uri endpoint, string? apiKey, HttpMessageHandler pacing)
    {
        var headers = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            headers["X-API-Key"] = apiKey;
        }

        var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = endpoint,
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = headers
        }, new HttpClient(pacing, disposeHandler: false) { Timeout = TimeSpan.FromMinutes(5) }, ownsHttpClient: true));

        var tools = await client.ListToolsAsync();
        Console.WriteLine($"{tools.Count} tools: {string.Join(", ", tools.Select(tool => tool.Name))}");
        return new StatisticsMcpService(client, tools.ToDictionary(tool => tool.Name, tool => tool.ProtocolTool.InputSchema));
    }

    public async Task<StatisticsResponse> CallAsync(StatisticsOperation operation, IReadOnlyDictionary<string, string> arguments, JsonObject? body)
    {
        if (!inputSchemas.TryGetValue(operation.Id, out var schema))
        {
            throw new InvalidOperationException($"The MCP server has no tool '{operation.Id}'.");
        }

        var toolArguments = arguments.ToDictionary(argument => argument.Key, argument => (object?)argument.Value);
        if (body is not null)
        {
            var takesRequest = schema.TryGetProperty("properties", out var properties) && properties.TryGetProperty("request", out _);
            if (takesRequest)
            {
                toolArguments["request"] = body;
            }
            else
            {
                foreach (var (name, value) in body)
                {
                    toolArguments[name] = value?.DeepClone();
                }
            }
        }

        var result = await client.CallToolAsync(operation.Id, toolArguments);
        var answer = result.StructuredContent is { } structured
            ? JsonNode.Parse(structured.GetRawText())
            : JsonNode.Parse(result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text
                ?? throw new InvalidOperationException($"MCP tool '{operation.Id}' returned no content."));
        var isError = result.IsError == true;
        return new StatisticsResponse(isError ? 0 : 200, isError, answer);
    }
}
