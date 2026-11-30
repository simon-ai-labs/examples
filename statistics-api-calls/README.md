# statistics-api-calls

.NET console walkthrough for the German Statistics Filing Service (eSTATISTIK.core) over REST and MCP, built
the same way as the other samples: there are no request or response classes. The routes, the parameter examples
and every request body come from the service's own contract (`/openapi/v1.json`), and every MCP tool has the name
of its REST operation (`operationId`).

- `StatisticsContract` reads the contract: route, path and query parameters, and the request examples of each operation.
- `StatisticsRestService` calls the routes; `StatisticsMcpService` connects to `/mcp` over Streamable HTTP and
  passes the body as the tool's `request` argument where the tool's input schema has one, property by property
  otherwise.
- `StatisticsBusinessCases` runs the same cases over both transports (below).
- `RequestPacingHandler` keeps REST and MCP together under the subscription's limit of 60 requests per minute
  (`STATISTICS_REQUESTS_PER_MINUTE`, default 55). Above it the service answers `429 rate_limited`.

**Nothing is transmitted.** The operations that reach eSTATISTIK.core (`check_delivery_officially`,
`submit_delivery`, …) are only called without .CORE credentials and must be refused before anything leaves the
service. `submit_delivery` is never called with credentials.

## Business cases

| Case | Operation · MCP tool | Expected result |
|---|---|---|
| Service | `GET /api/v1/capabilities` · `get_capabilities`, `POST /api/v1/core/ping` · `ping_core` | surveys listed, `productionDeliveriesAllowed: false`; the entry point is reachable |
| Survey versions | `list_surveys` → `get_survey_requirements` | for every implemented version (Verdiensterhebung 4 and 3): requirements with record types and a complete example |
| Check, generate, check the document | `validate_verdiensterhebung` → `generate_verdiensterhebung_xml` → `validate_delivery_xml` → `inspect_delivery_locally` (level `data`) | the example of the requirements and every contract example (Erstmeldung, Berichtigung) are valid, generate a DatML/RAW test delivery (`test kennung="100"`) that is valid XStatistik 2.1 and passes CORE.inspector with the survey description. The documents are saved under `output/<transport>/xml/`. |
| Known-bad Verdiensterhebung | `validate_verdiensterhebung`, `generate_verdiensterhebung_xml` | `geschlecht` 9 and `berichtsempfaenger` 17: `invalid_key` at the field; no person record: `required`; no document for an invalid request (`422 validation_failed`); an empty request `400 invalid_request`; version 9 `404 unsupported_survey` |
| Survey database | `list_survey_descriptions` (0689) → `get_survey_description` → `parse_survey_identifier` | every description with its features; every listed resource key and the survey id parse as valid keys of survey 1068921400499; `12` and a short survey id: `400 invalid_request` |
| General JSON model | `validate_survey_delivery` → `generate_survey_xml` → document checks | valid with CORE.inspector applied; `Geschlecht` 9: CORE.inspector `43010`; an unknown data group: `unknown_data_group` |
| Documents and protocols | `validate_delivery_xml`, `inspect_delivery_locally`, `translate_protocol` | every contract example valid; a mismatched tag `malformed_xml`; a non-DatML document CORE.inspector `14001`; the synthetic protocol `accepted` at check level 4; a non-DatML/RES document `422 protocol_unreadable` |
| Nothing without credentials | every example of `list_released_surveys`, `get_survey_resource`, `get_common_resource`, `check_delivery_officially`, `submit_delivery`, `get_delivery_protocol` without `credentials` | `400 invalid_request` (field `Credentials`) |

A step that does not get its expected result is printed in red with the service's error or the codes of its
findings, the run continues and exits with 1 at the end. Every step, with its status and duration, goes to
`output/rest/summary.json` and `output/mcp/summary.json`.

### Result against dev, 2026-11-30

| Transport | Steps | Passed | Failed |
|---|---|---|---|
| REST | 71 | 71 | 0 |
| MCP | 71 | 71 | 0 |

Deployment of simon-ai-labs/statistics-filing-service-api#26, which fixed what the first run found: the resource
keys listed by `list_survey_descriptions` lacked their leading digit, so `parse_survey_identifier` refused them;
over MCP a missing argument (`list_released_surveys` without `credentials`) was an `internal_error`, and an
incomplete request was checked instead of refused with `invalid_request` as over REST.

The recorded runs are under [output](output/): `summary.json` and the generated DatML/RAW documents per transport.

## Run

```bash
dotnet run --project statistics-api-calls/statistics-api-calls.csproj -- https://dev.statistics-filing-service-api.simon-ai-enterprise.de <API_KEY>
```

The first argument may be `rest` or `mcp`; without it both walkthroughs run. Settings come from the environment,
User Secrets or a `.env` file: `STATISTICS_API_BASE_URL`, `STATISTICS_API_KEY` (required on every route, `/mcp`
included) and `STATISTICS_REQUESTS_PER_MINUTE`.
