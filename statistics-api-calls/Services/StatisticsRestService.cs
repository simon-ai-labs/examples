using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace StatisticsServices.Samples.Services;

/// <summary>
/// Runs the business cases over REST without request or response classes: the route of each operation comes
/// from the contract, path parameters are put into it and the remaining arguments become the query string.
/// </summary>
public sealed class StatisticsRestService(HttpClient http, string? apiKey) : IStatisticsTransport
{
    public string Name => "rest";

    public async Task<StatisticsResponse> CallAsync(StatisticsOperation operation, IReadOnlyDictionary<string, string> arguments, JsonObject? body)
    {
        var path = operation.Path;
        var query = new List<string>();
        foreach (var (name, value) in arguments)
        {
            if (operation.PathParameters.Contains(name))
            {
                path = path.Replace("{" + name + "}", Uri.EscapeDataString(value), StringComparison.Ordinal);
            }
            else
            {
                query.Add($"{Uri.EscapeDataString(name)}={Uri.EscapeDataString(value)}");
            }
        }

        var uri = path.TrimStart('/') + (query.Count > 0 ? "?" + string.Join('&', query) : string.Empty);
        using var request = new HttpRequestMessage(operation.Method, uri);
        // POST without a body still needs Content-Length (ping_core), so an empty JSON object is sent.
        if (operation.Method == HttpMethod.Post)
        {
            request.Content = JsonContent.Create(body ?? new JsonObject());
        }

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.Add("X-API-Key", apiKey);
        }

        using var response = await http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var status = (int)response.StatusCode;
        return new StatisticsResponse(status, status >= 400, string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text));
    }
}
