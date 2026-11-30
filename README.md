# Simon AI Service Examples

Sample code for four services. Each section below opens with a click and holds everything about one
service: its project, the copy-paste prompt for building your own tool with an AI assistant, what the
walkthrough covers and how to run it.

| Service | What it does | Links |
|---|---|---|
| European & German E-Invoicing Service | Validates, reads, generates, converts and renders XRechnung, ZUGFeRD, Peppol and EN 16931 electronic invoices | [Service](https://invoice-service-api.simon-ai-enterprise.de) · [API documentation](https://invoice-service-api.simon-ai-enterprise.de/docs/) |
| Pillar Two & CbC Reporting Service (development) | Validates, reads and generates OECD Pillar Two GloBE Information Returns (GIR) and validates and reads Country-by-Country Reports (CbCR) | [Service](https://minimum-tax-api-dev.simon-ai-enterprise.de) · [API documentation](https://minimum-tax-api-dev.simon-ai-enterprise.de/docs/) |
| German Tax Filing Service | Checks, prints and test-transmits German tax filings to ELSTER | [Service](https://filing-service-api.simon-ai-enterprise.de) · [API documentation](https://filing-service-api.simon-ai-enterprise.de/docs/) |
| German Statistics Filing Service (development) | Checks, generates and transmits statistical reports (DatML/RAW) through eSTATISTIK.core, starting with the Verdiensterhebung | [Service](https://dev.statistics-filing-service-api.simon-ai-enterprise.de) · [API documentation](https://dev.statistics-filing-service-api.simon-ai-enterprise.de/docs/) |

## Prerequisites and build

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
- Access to a deployment of the service the sample talks to, and an `X-API-Key` where it requires one

```bash
dotnet build examples.sln
```

## Services

<details>
<summary><strong>European & German E-Invoicing Service</strong> — <code>invoice-api-calls</code></summary>

### Project

**[invoice-api-calls](invoice-api-calls/)**: .NET console walkthrough for the REST API and MCP interface. It has no request or response classes: requests are built at runtime from the service's own JSON definitions.

- `InvoiceBusinessCases` walks through every business case of the service (see below), once over each transport.
- `InvoiceRestService` reads `/docs`, follows it to the OpenAPI description, looks up each operation there and builds the request body from its schema.
- `InvoiceMcpService` connects to `/mcp` over Streamable HTTP, lists the tools and builds each call's arguments from the tool's input schema.

### Build your own tool

**[invoice-api-calls/vibe-coding.md](invoice-api-calls/vibe-coding.md)**: a complete prompt for building your own tool on the European & German E-Invoicing Service with an AI assistant. Copy the whole file into the AI chat (ChatGPT, Claude, Copilot, Cursor, …) and send it. The AI then guides you stage by stage from the first idea through setup, the business cases, error handling, test automation with code coverage, SAST, SCA and DAST to a shippable tool with a CI pipeline.

### Business cases in the walkthrough

| Business case | Endpoint · MCP tool | What the walkthrough does |
|---|---|---|
| Query capabilities | `GET /v1/capabilities` · `invoice_capabilities` | Lists formats, versions, syntaxes, input/output types and the profiles per operation. The versions used in all following cases are taken from here. |
| Check an incoming invoice | `POST /v1/invoices/validate` · `validate_invoice` | Validates the KoSIT test invoice (XSD, EN 16931 and XRechnung Schematron, code lists, calculation rules), then a variant without BuyerReference (BT-10) and expects rule `BR-DE-15` with its BT path, the reason to reject the invoice. Generated invoices are validated too, which includes PDF/A-3b for hybrid PDFs. |
| Read an incoming invoice | `POST /v1/invoices/read` · `read_invoice` | Turns the XML into the canonical JSON model (`InvoiceDto`) with detected representation and validation result, as for an ERP import. Saved as `invoice.json`. |
| Generate an outgoing invoice | `POST /v1/invoices/generate` · `generate_invoice` | Generates an XRechnung UBL (B2G) and a ZUGFeRD EN 16931 invoice (B2B) from the JSON read before, or from `INVOICE_CANONICAL_JSON_PATH`. Prints warnings and validates the result. |
| Convert the format | `POST /v1/invoices/convert` · `convert_invoice` | Converts XRechnung UBL to XRechnung CII and to ZUGFeRD EN 16931 and prints the warnings for information lost in the conversion. |
| Render the invoice for people | `POST /v1/invoices/render` · `render_invoice` | Renders the converted XRechnung as HTML and PDF for a visual check, an approval workflow or an archive view. |

All results are written to `output/rest` and `output/mcp`.

The bundled `01.06_minimal_test_ubl.xml` is an unmodified positive reference
invoice from the official [KoSIT XRechnung Test Suite](https://github.com/itplr-kosit/xrechnung-testsuite).
Its pinned upstream source and license are recorded in
[invoice-api-calls/TestInvoices/NOTICE.md](invoice-api-calls/TestInvoices/NOTICE.md).
The walkthrough also validates an in-memory negative variant without BuyerReference
(BT-10) and expects the XRechnung Schematron rule `BR-DE-15` to fail.

### Run both walkthroughs

```bash
dotnet run --project invoice-api-calls/invoice-api-calls.csproj -- https://invoice-service-api.simon-ai-enterprise.de <YOUR_API_KEY>
```

Without `rest` or `mcp` as the first argument, the REST walkthrough runs first and the MCP walkthrough after it. Converted and rendered documents are written to `output/rest` and `output/mcp`.

### Run the REST walkthrough

For a local service:

```bash
dotnet run --project invoice-api-calls/invoice-api-calls.csproj -- rest http://localhost:5000
```

For a Marketplace deployment:

```bash
dotnet run --project invoice-api-calls/invoice-api-calls.csproj -- rest https://invoice-service-api.simon-ai-enterprise.de <YOUR_API_KEY>
```

The API key can also be provided with the `INVOICE_API_KEY` environment variable or .NET User Secrets. The base URL can be set with `INVOICE_API_BASE_URL`.

### Run the MCP walkthrough

The MCP endpoint is `/mcp`. Pass the service base URL and optional Marketplace API key:

```bash
dotnet run --project invoice-api-calls/invoice-api-calls.csproj -- mcp https://invoice-service-api.simon-ai-enterprise.de <YOUR_API_KEY>
```

For local development:

```bash
dotnet run --project invoice-api-calls/invoice-api-calls.csproj -- mcp http://localhost:5000
```

MCP settings can also be supplied through environment variables:

```bash
export INVOICE_API_BASE_URL="https://invoice-service-api.simon-ai-enterprise.de"
export INVOICE_API_KEY="your-api-key"
dotnet run --project invoice-api-calls/invoice-api-calls.csproj -- mcp
```

The MCP walkthrough uses one session for all tool calls. Both walkthroughs run all
business cases. `generate_invoice` uses the invoice read from the KoSIT sample
unless `INVOICE_CANONICAL_JSON_PATH` points to your own JSON file containing an `InvoiceDto`:

```bash
export INVOICE_CANONICAL_JSON_PATH="./invoice.json"
dotnet run --project invoice-api-calls/invoice-api-calls.csproj -- mcp
```

The canonical invoice schema and supported target combinations are defined by
the service's `/openapi/v1.json` and `/v1/capabilities` endpoints.

</details>

<details>
<summary><strong>Pillar Two & CbC Reporting Service</strong> — <code>minimum-api-calls</code></summary>

### Project

**[minimum-api-calls](minimum-api-calls/)**: .NET console walkthrough for the Pillar Two & CbC Reporting Service over REST and MCP, built the same way as `invoice-api-calls`: requests come from the OpenAPI description behind `/docs` and from the MCP tools' input schemas, without request or response classes.

- `MinimumTaxBusinessCases` runs every business endpoint for every country: it validates a positive, a technical (XSD) negative and a business-rule negative document for both GIR and CbCR, reads each GIR into the typed model and generates it again, answers each GIR with an accepting and a rejecting status message and reads them back, and reads each CbCR.
- `MinimumTaxRestService` and `MinimumTaxMcpService` are the two transports; the test documents and their expected results are described in [minimum-api-calls/TestDocuments/README.md](minimum-api-calls/TestDocuments/README.md).

### Build your own tool

**[minimum-api-calls/vibe-coding-minimum-tax.md](minimum-api-calls/vibe-coding-minimum-tax.md)**: the same prompt for the Pillar Two & CbC Reporting Service: checking, reading and generating GIRs, GIR status messages, and checking and reading CbC reports, with the test documents from `minimum-api-calls` as the reference results.

### Test matrix

For each of the 27 EU jurisdictions the service lists in `/v1/capabilities`, over REST and over MCP:

| Business case | Endpoint · MCP tool | Expected result |
|---|---|---|
| Check a GIR | `POST /v1/gir/validate` · `validate_gir` | positive: valid and complete under `<CC>-GIR-2025-08`; XSD negative: `SCHEMA-ERR` (`xsd` layer); business negative: OECD rule `60020` |
| Read and generate a GIR | `gir/read` · `read_gir` → `gir/generate` · `generate_gir` → `validate_gir` | the model names the UPE with its TIN; the generated GIR is valid and complete under the same national pack |
| Read and generate the GIR document | `gir/read` · `read_gir` (`document`) → `gir/generate` · `generate_gir` → `validate_gir` | the document is the OECD payload in the schema's own structure; generated again it states exactly what the original stated and is valid and complete under the national pack |
| Correct the filing | `read_gir` (`document`) → `generate_gir` (GIR102) → `validate_gir` with the filing history | FilingInfo resent as OECD0, every other record OECD2 with a new DocRefId in the national format; against the accepted first filing no pack finds anything, AT, IE, LU and PL withhold named rules that need records only the authority holds; a correction of a record never filed is refused |
| Report the processing status | `gir/status-message/generate` · `generate_gir_status_message` → `gir/status-message/read` · `read_gir_status_message` | the positive is answered `Accepted`, the business negative `Rejected` with exactly the rule codes its validation found, and both read back unchanged |
| Check a CbCR | `POST /v1/cbcr/validate` · `validate_cbcr` | positive: valid; XSD negative: `CBCR-SCHEMA-ERR`; business negative: `CBCR-SEM-002` |
| Read a CbCR | `POST /v1/cbcr/read` · `read_cbcr` | valid, with the country as transmitting country |
| Reject invalid input | `generate_gir`, `read_gir`, `read_cbcr`, `validate_cbcr` | an unknown country, currency or TIN type, a constituent entity without owners and a reported computation without its figures are refused with 422 naming the field; a CbCR sent to `gir/read` and a GIR sent to `cbcr/read` with 400; a CbCR total of 0 against non-zero parts is reported as `CBCR-SEM-004`. The service states no value the caller did not give. |

Before the business cases, the REST walkthrough checks the operational endpoints `GET /health` and `GET /api/status`, which have no MCP tool. That makes 386 steps per transport: 81 GIR and 81 CbCR checks, 27 GIR reads, 27 regenerations, 27 document round trips, 54 corrections, 54 status messages, 27 CbCR reads and 8 refused inputs, plus the two operational endpoints over REST. A step that does not get its expected result is printed with its issues or the service's error, the run continues with the next country and exits with 1 at the end. Results go to `output/rest` and `output/mcp`: per country the read GIR model and document, the generated GIRs, the corrections and the read CbCR model, and `summary.json` with every step.

Against the dev deployment of 2026-10-30 (simon-ai-labs/minimum-tax-api#27, commit e2c8f46), all 386 steps pass over REST and over MCP.

### Run the walkthroughs

```bash
dotnet run --project minimum-api-calls/minimum-api-calls.csproj -- https://minimum-tax-api-dev.simon-ai-enterprise.de
```

As for the invoices, `rest` or `mcp` as the first argument runs one transport only, an API key can follow the URL, and the settings can come from `MINIMUM_TAX_API_BASE_URL` and `MINIMUM_TAX_API_KEY`:

```bash
dotnet run --project minimum-api-calls/minimum-api-calls.csproj -- mcp https://minimum-tax-api-dev.simon-ai-enterprise.de
```

</details>

<details>
<summary><strong>German Tax Filing Service</strong> — <code>filing-api-calls</code></summary>

### Project

**[filing-api-calls](filing-api-calls/)**: .NET console walkthrough for the German Tax Filing Service over REST and MCP, built the same way as `invoice-api-calls`: the routes come from `/openapi/index.json` (REST) and `list_filing_routes` (MCP), every request body is an example from the published contract, and only the latest Stand of each Datenart is called. A `perf` mode load-tests `validate` and `preview`. Details in [filing-api-calls/README.md](filing-api-calls/README.md).

### Build your own tool

**[filing-api-calls/vibe-coding.md](filing-api-calls/vibe-coding.md)**: the same prompt for the German Tax Filing Service: finding the route and contract of a filing type and year, checking and printing filings, and test transmissions to ELSTER that are sent only on purpose and never resent after an uncertain failure.

### Business cases in the walkthrough

For the latest Stand of every Datenart (147 over REST, 136 over MCP, which has no tools for the Abfrage and SpezRecht routes):

| Step | Endpoint · MCP tool | Expected result |
|---|---|---|
| Reference filing | `POST /api/ustva/2026/validate` | The bundled test filing is valid (one hint `11085154`, missing W-IdNr.); with a four-digit postcode it is rejected (`FILING_SCHEMA_VIOLATION`). |
| Check every example | `validate` · `validate_filing` | Each request example of the contract is valid (`error: false`). |
| Refuse a request without data | `validate` with `{}` | `400`. |
| Print a filing | `preview` · `preview_filing` | Valid, the official PDF is saved under `output/<transport>/pdf/`. |
| Nothing is sent without credentials | `filings`, `decode`, Abfrage and SpezRecht routes without `certificate` | `400` before anything reaches ELSTER. |
| Test transmission | `filings` · `simulate_filing` with `simulation: true` | Optional (`FILING_SIMULATE=true`), signed with the ERiC test certificate of the service. Never retried automatically. |

Against the production deployment of 2026-11-08 (simon-ai-labs/filing-service-api#265, commit 16de955) all 543 steps pass over REST and all 529 over MCP. The performance test answers every request correctly and stays below its 2 s p95 limit up to concurrency 25. At concurrency 50 it passed in one run (validate 109 requests/s, p95 640 ms) and failed in the second one: validate p95 31.8 s and preview p95 2.2 s, while new Cloud Run instances loaded ERiC. The recorded runs are under [filing-api-calls/output](filing-api-calls/output/).

### Run the walkthrough

```bash
dotnet run --project filing-api-calls/filing-api-calls.csproj -- https://filing-service-api.simon-ai-enterprise.de
```

An API key can follow the URL; `rest`, `mcp` or `perf` before it runs one part only. The settings can also come from `FILING_API_BASE_URL`, `FILING_API_KEY`, `FILING_SIMULATE`, `FILING_TEST_CERTIFICATE` and `FILING_PERF_*`.

</details>

<details>
<summary><strong>German Statistics Filing Service</strong> — <code>statistics-api-calls</code></summary>

### Project

**[statistics-api-calls](statistics-api-calls/)**: .NET console walkthrough for the German Statistics Filing Service over REST and MCP, built the same way as the other samples: routes, parameters and request bodies come from `/openapi/v1.json`, and each MCP tool has the name of its REST operation. Requests are paced below the subscription's limit of 60 per minute. Nothing is transmitted to eSTATISTIK.core: the .CORE operations are only called without credentials. Details in [statistics-api-calls/README.md](statistics-api-calls/README.md).

### Business cases in the walkthrough

| Step | Endpoint · MCP tool | Expected result |
|---|---|---|
| Service | `GET /api/v1/capabilities` · `get_capabilities`, `POST /api/v1/core/ping` · `ping_core` | Surveys listed, production deliveries off, entry point reachable. |
| Check, generate and inspect a Verdiensterhebung | `validate_verdiensterhebung` → `generate_verdiensterhebung_xml` → `validate_delivery_xml` → `inspect_delivery_locally` | For versions 4 and 3, the requirements example and every contract example are valid and become a DatML/RAW test delivery that passes CORE.inspector. Saved under `output/<transport>/xml/`. |
| Refuse bad data | same operations | Wrong keys, no person record, an empty request and an unknown version are reported with the expected finding or error. |
| Survey database and general model | `list_survey_descriptions`, `get_survey_description`, `parse_survey_identifier`, `validate_survey_delivery`, `generate_survey_xml` | Descriptions of statistic 0689, every listed resource key parsed again, the general JSON model checked and generated. |
| Documents and protocols | `validate_delivery_xml`, `inspect_delivery_locally`, `translate_protocol` | Contract examples valid, broken documents reported. |
| Nothing without credentials | `check_delivery_officially`, `submit_delivery` and the other .CORE operations | `400 invalid_request` before anything is sent. |

Against the dev deployment of 2026-11-30 (simon-ai-labs/statistics-filing-service-api#26), all 71 steps pass over REST and over MCP. The recorded runs are under [statistics-api-calls/output](statistics-api-calls/output/).

### Run the walkthrough

```bash
dotnet run --project statistics-api-calls/statistics-api-calls.csproj -- https://dev.statistics-filing-service-api.simon-ai-enterprise.de <YOUR_API_KEY>
```

`rest` or `mcp` before the URL runs one transport only. The settings can also come from `STATISTICS_API_BASE_URL`, `STATISTICS_API_KEY` and `STATISTICS_REQUESTS_PER_MINUTE`.

</details>

Sample code notice: These examples are intentionally minimal and intended to demonstrate API integration. Production applications should add appropriate error handling, secret management, retries, logging and monitoring.
