using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Azure.Functions.Worker.OpenTelemetry;
using Microsoft.Extensions.Hosting;
using PostAgent;
using PostAgent.Shared.Infrastructure;

var builder = FunctionsApplication.CreateBuilder(args);

// Application Insights 3 over OpenTelemetry (ADR-0032); host.json sets the host to OpenTelemetry too, so the two correlate.
builder.Services.AddOpenTelemetry().UseFunctionsWorkerDefaults();
builder.Services.AddApplicationInsightsTelemetryWorkerService();
builder.Services.AddPostAgent(builder.Configuration);

// WTelegramClient logs every connection and session event at Information; only its warnings and errors are worth the log quota.
builder.Logging.AddFilter("WTelegram", LogLevel.Warning);

var app = builder.Build();

// WTelegramClient logs (a static hook of the library) go to the common ILogger.
var wtelegramLog = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("WTelegram");
WTelegram.Helpers.Log = (level, text) => wtelegramLog.Log((LogLevel)level, "{Text}", text);

await app.Services.EnsureLocalResourcesAsync(app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);
await app.RunAsync();
