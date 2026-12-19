# Send telemetry through OpenTelemetry with Application Insights 3

- Status: Accepted
- Date: 2026-12-19
- Deciders: owner

## Context

The worker sent telemetry with the Application Insights SDK 2.23 (`Microsoft.ApplicationInsights.WorkerService`) and `Microsoft.Azure.Functions.Worker.ApplicationInsights` 2.51,
which is the latest version of that package and still requires the 2.x SDK. The host used its own Application Insights SDK, with adaptive sampling set in `host.json`.
The owner asked to move to Application Insights 3 together with the other package updates (2026-12-19).

Application Insights 3 is built on OpenTelemetry and the Azure Monitor exporter. It removes `ITelemetryInitializer`, which `TelegramTokenRedactor` used to take the
bot token out of the dependency URLs (the token is part of every Bot API path, `/bot{token}/...`), and adaptive sampling.
The Azure Functions guide (`opentelemetry-howto`, read 2026-12-19) names this path for the isolated worker: `Microsoft.Azure.Functions.Worker.OpenTelemetry` with
`UseFunctionsWorkerDefaults()`, `Microsoft.ApplicationInsights.WorkerService` 3.x (or the Azure Monitor exporter) and `"telemetryMode": "OpenTelemetry"` in `host.json`.

## Decision

We send the worker's telemetry with `Microsoft.ApplicationInsights.WorkerService` 3.x and `Microsoft.Azure.Functions.Worker.OpenTelemetry` (`src/PostAgent.Functions/Program.cs`),
and the host's with `"telemetryMode": "OpenTelemetry"`. `TelegramTokenRedactor` is an OpenTelemetry span processor that replaces the token in the name and every tag of a span when it ends.

## Options considered

- **Application Insights 3 over OpenTelemetry, host in OpenTelemetry mode** (chosen): the supported path for the isolated worker; host and worker spans share one trace;
  keeps `AddApplicationInsightsTelemetryWorkerService` and the `APPLICATIONINSIGHTS_CONNECTION_STRING` setting Terraform already sets. Cons: the
  `logging.applicationInsights` section of `host.json` no longer applies, sampling is rate limited, and the redactor had to be rewritten.
- **The Azure Monitor exporter without the Application Insights package**: the same pipeline with one package less. Cons: the connection string, sampling and
  Live Metrics options are configured by hand; nothing else in the app needs it smaller.
- **Stay on Application Insights 2.23**: no work. Cons: the 2.x SDK only gets fixes, and every other telemetry package moves to OpenTelemetry.

## Consequences

- The exporter is added by a hosted service when the host starts, after every processor registered with `ConfigureOpenTelemetryTracerProvider`, so the
  redactor runs before the export whatever the registration order. `NotificationsServicesTests` (integration) sends a Bot API call through the real pipeline to a stub
  of the ingestion endpoint and checks that the token never leaves the app.
- Sampling is the Application Insights 3 default, rate-limited traces; logs follow the decision of their trace. At this app's volume nothing is dropped; revisit if
  traces go missing in a busy hour.
- The Application Insights tables (`requests`, `dependencies`, `traces`, `exceptions`) stay, so the queries in the docs keep working; a custom dimension of a log can have
  another name, and `ILogger` scopes are not exported unless `IncludeScopes` is turned on.
- Revisit when `Microsoft.Azure.Functions.Worker.OpenTelemetry` changes what `UseFunctionsWorkerDefaults` sets up.

## Updates

<!-- Append dated notes only (YYYY-MM-DD: note). Never rewrite the sections above after acceptance. -->
