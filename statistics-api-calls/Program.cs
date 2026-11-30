using System.Text.Json.Nodes;
using StatisticsServices.Samples.Configuration;
using StatisticsServices.Samples.Services;

// Usage: [rest|mcp] [baseUrl] [apiKey]. Without a mode the REST and MCP walkthroughs run.
var mode = args.FirstOrDefault()?.ToLowerInvariant() is "rest" or "mcp" ? args[0].ToLowerInvariant() : null;
var (baseUrl, apiKey) = ConfigurationHelper.ResolveConnectionSettings(mode is null ? args : args[1..]);
var baseUri = new Uri(baseUrl.TrimEnd('/') + "/");

Console.WriteLine($"German Statistics Filing Service: {baseUri} (docs: {new Uri(baseUri, "docs/")})");
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine("Notice: No STATISTICS_API_KEY supplied. The service rejects requests without an X-API-Key.");
}

try
{
    // STATISTICS_REQUESTS_PER_MINUTE: the limit of the subscription, shared by REST and MCP (default 60, minus a margin).
    var requestsPerMinute = int.Parse(ConfigurationHelper.GetSetting("STATISTICS_REQUESTS_PER_MINUTE") ?? "55");
    using var pacing = new RequestPacingHandler(requestsPerMinute);
    Console.WriteLine($"Paced to {requestsPerMinute} requests per minute (STATISTICS_REQUESTS_PER_MINUTE).");
    using var http = new HttpClient(pacing, disposeHandler: false) { BaseAddress = baseUri, Timeout = TimeSpan.FromMinutes(5) };

    // Both transports take their request bodies from the published contract.
    WalkthroughOutput.Step($"Reading the contract from {new Uri(baseUri, "openapi/v1.json")}");
    var contract = StatisticsContract.Read(JsonNode.Parse(await http.GetStringAsync("openapi/v1.json"))!);
    Console.WriteLine($"{contract.Operations.Count} operations, {contract.Operations.Sum(operation => operation.Examples.Count)} request examples.");
    var exitCode = 0;

    if (mode is null or "rest")
    {
        Title("REST walkthrough");
        exitCode |= await new StatisticsBusinessCases(new StatisticsRestService(http, apiKey), contract).RunAsync();
    }

    if (mode is null or "mcp")
    {
        Title("MCP walkthrough");
        await using var mcp = await StatisticsMcpService.ConnectAsync(new Uri(baseUri, "mcp"), apiKey, pacing);
        exitCode |= await new StatisticsBusinessCases(mcp, contract).RunAsync();
    }

    return exitCode;
}
catch (Exception ex)
{
    // The one place where failures are reported; the services let every exception through.
    WalkthroughOutput.Write(ConsoleColor.Red, $"\n[ERROR] {ex.Message}");
    return 1;
}

static void Title(string title) =>
    WalkthroughOutput.Write(ConsoleColor.White, $"\n==================== {title} ====================");
