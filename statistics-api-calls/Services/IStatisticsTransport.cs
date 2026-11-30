using System.Text.Json.Nodes;

namespace StatisticsServices.Samples.Services;

/// <summary>
/// The answer of one call. Over REST <see cref="Status"/> is the HTTP status; over MCP it is <c>200</c> for a
/// result and <c>0</c> for a tool error. Either way a refusal carries the service's uniform error
/// (<c>code</c>, <c>message</c>, <c>field</c>, <c>details</c>) as <see cref="Body"/>.
/// </summary>
public sealed record StatisticsResponse(int Status, bool IsError, JsonNode? Body)
{
    public string? ErrorCode => IsError ? Body?["code"]?.GetValue<string>() : null;
}

/// <summary>One way to reach the operations: REST or MCP.</summary>
public interface IStatisticsTransport
{
    /// <summary>Short name used in console output and as the output folder.</summary>
    string Name { get; }

    /// <summary>
    /// Calls one operation of the contract. <paramref name="arguments"/> are its path and query parameters,
    /// <paramref name="body"/> its request body. A refusal is returned, not thrown, so the business cases can
    /// check that the service refuses what it must refuse.
    /// </summary>
    Task<StatisticsResponse> CallAsync(StatisticsOperation operation, IReadOnlyDictionary<string, string> arguments, JsonObject? body);
}
