using System.Text.Json.Nodes;

namespace StatisticsServices.Samples.Services;

/// <summary>One operation of the contract. Its <c>operationId</c> is also the name of its MCP tool.</summary>
public sealed record StatisticsOperation(
    string Id,
    HttpMethod Method,
    string Path,
    IReadOnlyList<string> PathParameters,
    IReadOnlyDictionary<string, string> ParameterExamples,
    IReadOnlyList<(string Name, JsonNode Body)> Examples);

/// <summary>
/// The service's own OpenAPI description (<c>/openapi/v1.json</c>): the route of every operation, the documented
/// examples of its parameters and its request examples. The walkthrough has no request classes; every request
/// body starts as one of these examples.
/// </summary>
public sealed class StatisticsContract
{
    private readonly Dictionary<string, StatisticsOperation> _operations;

    private StatisticsContract(Dictionary<string, StatisticsOperation> operations) => _operations = operations;

    public IReadOnlyCollection<StatisticsOperation> Operations => _operations.Values;

    public StatisticsOperation this[string operationId] => _operations.TryGetValue(operationId, out var operation)
        ? operation
        : throw new InvalidOperationException($"The contract has no operation '{operationId}'.");

    /// <summary>A copy of one request example, so a case can change it without touching the others.</summary>
    public JsonObject Example(string operationId, string? name = null)
    {
        var examples = this[operationId].Examples;
        var example = name is null ? examples[0] : examples.First(candidate => candidate.Name == name);
        return example.Body.DeepClone().AsObject();
    }

    public static StatisticsContract Read(JsonNode document)
    {
        var operations = new Dictionary<string, StatisticsOperation>();
        foreach (var (path, methods) in document["paths"]!.AsObject())
        {
            foreach (var (method, operation) in methods!.AsObject())
            {
                var parameters = operation!["parameters"]?.AsArray().Select(parameter => parameter!).ToList() ?? [];
                var examples = operation["requestBody"]?["content"]?["application/json"]?["examples"]?.AsObject()
                    .Select(example => (example.Key, example.Value!["value"]!.DeepClone()))
                    .ToList() ?? [];
                var id = operation["operationId"]!.GetValue<string>();
                operations[id] = new StatisticsOperation(
                    id,
                    HttpMethod.Parse(method),
                    path,
                    parameters.Where(parameter => parameter["in"]!.GetValue<string>() == "path")
                        .Select(parameter => parameter["name"]!.GetValue<string>())
                        .ToList(),
                    parameters.Where(parameter => parameter["example"] is not null)
                        .ToDictionary(parameter => parameter["name"]!.GetValue<string>(), parameter => parameter["example"]!.ToString()),
                    examples);
            }
        }

        return new StatisticsContract(operations);
    }
}
