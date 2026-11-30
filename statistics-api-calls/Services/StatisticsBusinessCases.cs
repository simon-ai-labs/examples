using System.Text.Json.Nodes;
using static StatisticsServices.Samples.Services.WalkthroughOutput;

namespace StatisticsServices.Samples.Services;

/// <summary>One checked call, as it is written to <c>summary.json</c>.</summary>
public sealed record StatisticsStep(string Operation, string Case, string Expected, int Status, bool Passed, string Detail, long Milliseconds);

/// <summary>
/// The business cases of the German Statistics Filing Service, run over one transport. Nothing is ever
/// transmitted: the operations that reach eSTATISTIK.core are only called without .CORE credentials and must be
/// refused before anything leaves the service.
/// <list type="bullet">
/// <item>Service: capabilities (production deliveries off) and the reachability of the entry point.</item>
/// <item>Every survey version from <c>list_surveys</c>: its requirements, and its complete example plus every
/// contract example checked, turned into DatML/RAW, checked as a document and inspected with CORE.inspector.</item>
/// <item>Known-bad Verdiensterhebung requests: wrong key, unknown receiving office, no person record, no document
/// for an invalid request, an empty request and an unknown version.</item>
/// <item>The survey database: descriptions of statistic 0689, each description in detail, each resource key and
/// the survey id parsed, and the general JSON model checked and generated, also with known-bad data.</item>
/// <item>Documents and protocols: the contract examples of validate, inspect and translate, and broken input.</item>
/// <item>The .CORE operations without credentials: <c>400 invalid_request</c>.</item>
/// </list>
/// </summary>
public sealed class StatisticsBusinessCases(IStatisticsTransport transport, StatisticsContract contract)
{
    private const string VerdiensterhebungStatistic = "0689";
    private readonly List<StatisticsStep> _steps = [];

    public async Task<int> RunAsync()
    {
        Step("Service: capabilities and the entry point");
        await ExpectAsync("get_capabilities", "capabilities", "surveys listed, production deliveries off", body =>
            body["surveys"] is JsonArray { Count: > 0 } && body["productionDeliveriesAllowed"]?.GetValue<bool>() == false);
        await ExpectAsync("ping_core", "entry-point", "reachable", body => body["reachable"]?.GetValue<bool>() == true);

        Step("Surveys this service implements");
        var surveys = await ExpectAsync("list_surveys", "surveys", "at least one survey", body => body is JsonArray { Count: > 0 });
        foreach (var survey in surveys?.AsArray() ?? [])
        {
            var id = survey!["id"]!.GetValue<string>();
            var version = survey["version"]!.GetValue<string>();
            Step($"{survey["name"]} ({id}), delivery agreement version {version}");
            var requirements = await ExpectAsync("get_survey_requirements", $"{id}-v{version}", "requirements with a complete example",
                body => body["example"] is JsonObject && body["recordTypes"] is JsonArray { Count: > 0 },
                new() { ["surveyId"] = id, ["version"] = version });
            if (id == "verdiensterhebung")
            {
                await RunVerdiensterhebungAsync(version, requirements?["example"]?.AsObject());
            }
        }

        await RefuseVerdiensterhebungAsync();
        await RunSurveyDatabaseAsync();
        await RunDocumentsAsync();
        await RefuseWithoutCredentialsAsync();
        return await SummarizeAsync();
    }

    /// <summary>Each request is checked, generated, checked as a document and inspected; the document is saved.</summary>
    private async Task RunVerdiensterhebungAsync(string version, JsonObject? requirementsExample)
    {
        var requests = contract["validate_verdiensterhebung"].Examples
            .Select(example => (example.Name, Body: example.Body.DeepClone().AsObject()))
            .ToList();
        if (requirementsExample is not null)
        {
            requests.Insert(0, ("requirements-example", requirementsExample));
        }

        var arguments = new Dictionary<string, string> { ["version"] = version };
        foreach (var (name, body) in requests)
        {
            await ExpectValidAsync("validate_verdiensterhebung", name, body.DeepClone().AsObject(), arguments);
            var generated = await ExpectAsync("generate_verdiensterhebung_xml", name, "a DatML/RAW document",
                answer => answer["xml"]?.GetValue<string>() is { Length: > 0 }, arguments, body.DeepClone().AsObject());
            if (generated?["xml"]?.GetValue<string>() is { } xml)
            {
                await SaveTextAsync(Path.Combine(transport.Name, "xml"), $"verdiensterhebung-v{version}-{name}.xml", xml);
                await CheckDocumentAsync(name, xml);
            }
        }
    }

    /// <summary>The generated document is valid XStatistik, a test delivery, and passes CORE.inspector up to the data level.</summary>
    private async Task CheckDocumentAsync(string name, string xml)
    {
        await ExpectAsync("validate_delivery_xml", name, "valid, test delivery", body =>
            body["valid"]?.GetValue<bool>() == true && body["test"]?.GetValue<bool>() == true,
            body: new JsonObject { ["xml"] = xml });
        await ExpectAsync("inspect_delivery_locally", name, "valid at level data with the survey description", body =>
            body["valid"]?.GetValue<bool>() == true && body["surveyDescriptionsApplied"]?.GetValue<bool>() == true,
            body: new JsonObject { ["xml"] = xml, ["inspectionLevel"] = "data" });
    }

    private async Task RefuseVerdiensterhebungAsync()
    {
        Step("Verdiensterhebung: known-bad requests");
        var version = new Dictionary<string, string> { ["version"] = contract["validate_verdiensterhebung"].ParameterExamples["version"] };

        var wrongKey = contract.Example("validate_verdiensterhebung");
        wrongKey["meldungen"]![0]!["personen"]![0]!["geschlecht"] = "9";
        await ExpectFindingAsync("validate_verdiensterhebung", "geschlecht-9", "invalid_key", "meldungen[0].personen[0].geschlecht", wrongKey.DeepClone().AsObject(), version);
        await ExpectErrorAsync("generate_verdiensterhebung_xml", "geschlecht-9", "validation_failed", 422, wrongKey, version);

        var unknownOffice = contract.Example("validate_verdiensterhebung");
        unknownOffice["meldungen"]![0]!["berichtsempfaenger"] = "17";
        await ExpectFindingAsync("validate_verdiensterhebung", "berichtsempfaenger-17", "invalid_key", "meldungen[0].berichtsempfaenger", unknownOffice, version);

        var noPerson = contract.Example("validate_verdiensterhebung");
        noPerson["meldungen"]![0]!["personen"] = new JsonArray();
        await ExpectFindingAsync("validate_verdiensterhebung", "no-person-record", "required", "meldungen[0].personen", noPerson, version);

        await ExpectErrorAsync("validate_verdiensterhebung", "empty-request", "invalid_request", 400, new JsonObject(), version);
        await ExpectErrorAsync("validate_verdiensterhebung", "unknown-version", "unsupported_survey", 404,
            contract.Example("validate_verdiensterhebung"), new() { ["version"] = "9" });
    }

    private async Task RunSurveyDatabaseAsync()
    {
        Step($"Survey database: descriptions of statistic {VerdiensterhebungStatistic}");
        var descriptions = await ExpectAsync("list_survey_descriptions", VerdiensterhebungStatistic, "at least one description",
            body => body is JsonArray { Count: > 0 }, new() { ["statisticId"] = VerdiensterhebungStatistic });

        foreach (var description in descriptions?.AsArray() ?? [])
        {
            var erhebungsId = description!["erhebungsId"]!.GetValue<string>();
            var version = description["version"]!.GetValue<string>();
            await ExpectAsync("get_survey_description", $"{erhebungsId}-{version}", "features and record types", body =>
                body["variables"] is JsonArray { Count: > 0 } && body["survey"]?["version"]?.GetValue<string>() == version,
                new() { ["erhebungsId"] = erhebungsId, ["version"] = version });

            // The listed resource key must be one the service itself can take apart again.
            var resourceKey = description["resourceKey"]!.GetValue<string>();
            await ExpectAsync("parse_survey_identifier", $"resource-key-{resourceKey}", $"valid key of survey {erhebungsId}", body =>
                body["valid"]?.GetValue<bool>() == true && body["surveyId"]?.GetValue<string>() == erhebungsId,
                new() { ["value"] = resourceKey });
        }

        var surveyId = contract["parse_survey_identifier"].ParameterExamples["value"];
        await ExpectAsync("parse_survey_identifier", $"survey-id-{surveyId}", "valid survey id of statistic 0689", body =>
            body["valid"]?.GetValue<bool>() == true && body["kind"]?.GetValue<string>() == "surveyId"
            && body["statisticId"]?.GetValue<string>() == VerdiensterhebungStatistic,
            new() { ["value"] = surveyId });
        await ExpectErrorAsync("parse_survey_identifier", "two-digits", "invalid_request", 400, null, new() { ["value"] = "12" });
        await ExpectErrorAsync("get_survey_description", "short-survey-id", "invalid_request", 400, null, new() { ["erhebungsId"] = "123" });

        Step("Survey database: the general JSON model");
        var operation = contract["validate_survey_delivery"];
        var arguments = new Dictionary<string, string>
        {
            ["erhebungsId"] = operation.ParameterExamples["erhebungsId"],
            ["version"] = operation.ParameterExamples["version"]
        };
        foreach (var (name, body) in operation.Examples)
        {
            await ExpectAsync("validate_survey_delivery", name, "valid, CORE.inspector applied", answer =>
                answer["valid"]?.GetValue<bool>() == true
                && answer["checksPerformed"]?.AsArray().Any(check => check?.GetValue<string>() == "officialLibrary") == true,
                arguments, body.DeepClone().AsObject());
            var generated = await ExpectAsync("generate_survey_xml", name, "a DatML/RAW document",
                answer => answer["xml"]?.GetValue<string>() is { Length: > 0 }, arguments, body.DeepClone().AsObject());
            if (generated?["xml"]?.GetValue<string>() is { } xml)
            {
                await SaveTextAsync(Path.Combine(transport.Name, "xml"), $"survey-{arguments["erhebungsId"]}-v{arguments["version"]}-{name}.xml", xml);
                await CheckDocumentAsync(name, xml);
            }
        }

        var outOfRange = contract.Example("validate_survey_delivery");
        var personRecord = outOfRange["meldungen"]![0]!["saetze"]!.AsArray().First(record => record!["datengruppe"]!.GetValue<string>() == "Personen")!;
        personRecord["merkmale"]!["Geschlecht"] = "9";
        await ExpectAsync("validate_survey_delivery", "geschlecht-9", "not valid, CORE.inspector 43010", answer =>
            answer["valid"]?.GetValue<bool>() == false
            && answer["findings"]?.AsArray().Any(finding => finding?["officialCode"]?.GetValue<string>() == "43010") == true,
            arguments, outOfRange);

        var unknownGroup = contract.Example("validate_survey_delivery");
        unknownGroup["meldungen"]![0]!["saetze"]!.AsArray().Add(new JsonObject { ["datengruppe"] = "Unbekannt", ["merkmale"] = new JsonObject() });
        await ExpectFindingAsync("validate_survey_delivery", "unknown-data-group", "unknown_data_group", null, unknownGroup, arguments);
    }

    private async Task RunDocumentsAsync()
    {
        Step("Documents and protocols");
        foreach (var (name, body) in contract["validate_delivery_xml"].Examples)
        {
            await ExpectValidAsync("validate_delivery_xml", name, body.DeepClone().AsObject());
        }

        foreach (var (name, body) in contract["inspect_delivery_locally"].Examples)
        {
            await ExpectValidAsync("inspect_delivery_locally", name, body.DeepClone().AsObject());
        }

        var broken = contract.Example("validate_delivery_xml");
        broken["xml"] = broken["xml"]!.GetValue<string>().Replace("<postleitzahl>", "<plz>", StringComparison.Ordinal);
        await ExpectFindingAsync("validate_delivery_xml", "mismatched-tag", "malformed_xml", null, broken);
        await ExpectAsync("inspect_delivery_locally", "not-datml-raw", "not valid, CORE.inspector 14001", answer =>
            answer["valid"]?.GetValue<bool>() == false
            && answer["findings"]?.AsArray().Any(finding => finding?["officialCode"]?.GetValue<string>() == "14001") == true,
            body: new JsonObject { ["xml"] = "<nope/>" });

        foreach (var (name, body) in contract["translate_protocol"].Examples)
        {
            await ExpectAsync("translate_protocol", name, "accepted, check level 4", answer =>
                answer["documentStatus"]?.GetValue<string>() == "accepted" && answer["checks"]?["level"]?.GetValue<int>() == 4,
                body: body.DeepClone().AsObject());
        }

        await ExpectErrorAsync("translate_protocol", "not-datml-res", "protocol_unreadable", 422, new JsonObject { ["protocol"] = "<x/>" });
    }

    /// <summary>
    /// Every example of the operations that reach eSTATISTIK.core, with its placeholder credentials removed:
    /// the service must refuse it with <c>400 invalid_request</c> before anything is sent.
    /// </summary>
    private async Task RefuseWithoutCredentialsAsync()
    {
        Step(".CORE operations without credentials: nothing is transmitted");
        foreach (var operation in contract.Operations.Where(operation => operation.Examples.Any(example => example.Body["credentials"] is not null)))
        {
            foreach (var (name, body) in operation.Examples)
            {
                var request = body.DeepClone().AsObject();
                request.Remove("credentials");
                await ExpectErrorAsync(operation.Id, $"{name}-without-credentials", "invalid_request", 400, request);
            }
        }
    }

    private Task<JsonNode?> ExpectValidAsync(string operationId, string name, JsonObject body, Dictionary<string, string>? arguments = null) =>
        ExpectAsync(operationId, name, "valid", answer => answer["valid"]?.GetValue<bool>() == true, arguments, body);

    /// <summary>The request is answered, but not valid, with a finding of this code (and field, where given).</summary>
    private Task<JsonNode?> ExpectFindingAsync(string operationId, string name, string code, string? field, JsonObject body, Dictionary<string, string>? arguments = null) =>
        ExpectAsync(operationId, name, $"not valid, {code}" + (field is null ? string.Empty : $" at {field}"), answer =>
            answer["valid"]?.GetValue<bool>() == false
            && answer["findings"]?.AsArray().Any(finding =>
                finding?["code"]?.GetValue<string>() == code
                && (field is null || finding["field"]?.GetValue<string>() == field)) == true,
            arguments, body);

    /// <summary>The request is refused with this error code; over REST also with this HTTP status.</summary>
    private async Task ExpectErrorAsync(string operationId, string name, string code, int restStatus, JsonObject? body, Dictionary<string, string>? arguments = null)
    {
        var expected = transport.Name == "rest" ? $"{restStatus} {code}" : $"tool error {code}";
        await CallAsync(operationId, name, expected, response =>
            response.ErrorCode == code && (transport.Name != "rest" || response.Status == restStatus), arguments, body);
    }

    /// <summary>The answer when it meets the expectation, otherwise <c>null</c>: a failed step hands nothing on.</summary>
    private async Task<JsonNode?> ExpectAsync(string operationId, string name, string expected, Func<JsonNode, bool> passes,
        Dictionary<string, string>? arguments = null, JsonObject? body = null)
    {
        var passed = false;
        var response = await CallAsync(operationId, name, expected,
            response => passed = !response.IsError && response.Body is { } answer && passes(answer), arguments, body);
        return passed ? response.Body : null;
    }

    private async Task<StatisticsResponse> CallAsync(string operationId, string name, string expected, Func<StatisticsResponse, bool> passes,
        Dictionary<string, string>? arguments, JsonObject? body)
    {
        var started = TimeProvider.System.GetTimestamp();
        var response = await transport.CallAsync(contract[operationId], arguments ?? [], body);
        var elapsed = (long)TimeProvider.System.GetElapsedTime(started).TotalMilliseconds;
        var passed = passes(response);
        Record(new StatisticsStep(operationId, name, expected, response.Status, passed, Describe(response), elapsed));
        return response;
    }

    private void Record(StatisticsStep step)
    {
        _steps.Add(step);
        Write(step.Passed ? ConsoleColor.Green : ConsoleColor.Red,
            $"  {(step.Passed ? "✔" : "✘")} {step.Operation,-31} {step.Case,-42} {step.Status,3} {step.Milliseconds,6} ms  {(step.Passed ? string.Empty : $"expected {step.Expected}: {step.Detail}")}");
    }

    private async Task<int> SummarizeAsync()
    {
        var failed = _steps.Where(step => !step.Passed).ToList();
        await SaveJsonAsync(transport.Name, "summary.json", System.Text.Json.JsonSerializer.SerializeToNode(_steps)!);
        Write(ConsoleColor.White, $"\n{transport.Name}: {_steps.Count} steps, {_steps.Count - failed.Count} passed, {failed.Count} failed.");
        foreach (var step in failed)
        {
            Write(ConsoleColor.Red, $"  ✘ {step.Operation} {step.Case}: expected {step.Expected}, got {step.Detail}");
        }

        return failed.Count == 0 ? 0 : 1;
    }

    /// <summary>The service's error, or the codes of the findings of a result that is not valid.</summary>
    private static string Describe(StatisticsResponse response)
    {
        if (response.IsError)
        {
            return $"{response.ErrorCode ?? response.Status.ToString()}: {response.Body?["message"]}";
        }

        var findings = response.Body is JsonObject answer ? answer["findings"]?.AsArray() : null;
        return findings is { Count: > 0 }
            ? "findings " + string.Join(", ", findings.Select(finding => $"{finding?["code"]}{(finding?["officialCode"] is { } official ? $" ({official})" : string.Empty)}").Distinct())
            : "no findings";
    }
}
