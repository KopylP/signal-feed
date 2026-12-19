using System.Net;
using Microsoft.ApplicationInsights.WorkerService;
using Microsoft.Azure.Functions.Worker.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenTelemetry.Trace;
using PostAgent.IntegrationTests.TelegramApi;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using Telegram.Bot.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace PostAgent.IntegrationTests.Shared.Notifications;

// The Bot API clients as the host registers them, resilience pipeline included, against the stub.
[Collection(TelegramApiCollection.Name)]
public sealed class NotificationsServicesTests(TelegramBotApiStub telegram) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        telegram.Reset();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        telegram.VerifyEveryRequestWasStubbed();
        return ValueTask.CompletedTask;
    }

    private ServiceProvider Services() => AddClients(new ServiceCollection()).BuildServiceProvider();

    private IServiceCollection AddClients(IServiceCollection services)
    {
        services
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IOptions<AgentOptions>>(Options.Create(OptionsFactory.Valid(o => o.TelegramBotToken = TelegramBotApiStub.Token)));
        services.AddNotifications();
        services.AddSingleton(ChatResolverFactory.For(TestChats.Owner));
        services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(telegram.CreateHandler));
        return services;
    }

    // The clients with telemetry as Program.cs sets it up, exporting to a stub of the Application Insights ingestion endpoint.
    // The exporter joins the pipeline when the host starts, as in the function app.
    private async Task<IHost> StartHostWithTelemetryAsync(WireMockServer ingestion)
    {
        ingestion.Given(Request.Create().UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(200).WithBody("""{"itemsReceived":1,"itemsAccepted":1,"errors":[]}"""));

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"] =
            $"InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint={ingestion.Urls[0]}/";
        builder.Services.AddOpenTelemetry().UseFunctionsWorkerDefaults();
        builder.Services.AddApplicationInsightsTelemetryWorkerService();
        AddClients(builder.Services);

        // Every trace, so the test does not depend on the rate-limited sampler; no Live Metrics, which would call Azure.
        builder.Services.Configure<ApplicationInsightsServiceOptions>(options =>
        {
            options.SamplingRatio = 1f;
            options.EnableQuickPulseMetricStream = false;
        });

        var host = builder.Build();
        await host.StartAsync(Ct);
        return host;
    }

    // Everything that reached the ingestion endpoint once the pipeline has exported what it holds.
    private static string ExportedTelemetry(IHost host, WireMockServer ingestion)
    {
        host.Services.GetRequiredService<TracerProvider>().ForceFlush();
        return string.Concat(ingestion.LogEntries
            .Where(e => e.RequestMessage?.Path.Contains("track", StringComparison.Ordinal) == true)
            .Select(e => e.RequestMessage?.Body));
    }

    // The bot token is part of every Bot API path, and the HTTP client span records the URL.
    [Fact]
    public async Task AddNotifications_WhenTelemetryIsOn_ExportsBotApiCallWithoutToken()
    {
        // Arrange
        telegram.SendMessage.Responds("Responses/Telegram/sendMessage.ok.json");
        using var ingestion = WireMockServer.Start();
        using var host = await StartHostWithTelemetryAsync(ingestion);

        // Act
        await host.Services.GetRequiredService<ITelegramNotifier>().SendToAsync(TestChats.Owner, "дайджест", Ct);

        // Assert
        var exported = ExportedTelemetry(host, ingestion);
        Assert.Contains("/bot***/sendMessage", exported, StringComparison.Ordinal);
        Assert.DoesNotContain(TelegramBotApiStub.Token, exported, StringComparison.Ordinal);
    }

    // A repeat after a timeout can deliver the same message twice, so a failed send is never repeated.
    [Fact]
    public async Task AddNotifications_WhenNotifierSendFails_DoesNotRepeatIt()
    {
        // Arrange
        telegram.SendMessage.Responds("Responses/Telegram/sendMessage.unavailable.json", HttpStatusCode.ServiceUnavailable);
        using var services = Services();

        // Act
        var send = () => services.GetRequiredService<ITelegramNotifier>().SendToAsync(TestChats.Owner, "дайджест", Ct);

        // Assert
        await Assert.ThrowsAsync<ApiRequestException>(send);
        Assert.Single(telegram.SendMessage.Requests());
    }

    [Fact]
    public async Task AddNotifications_WhenPanelSendFails_DoesNotRepeatIt()
    {
        // Arrange
        telegram.SendMessage.Responds("Responses/Telegram/sendMessage.unavailable.json", HttpStatusCode.ServiceUnavailable);
        using var services = Services();

        // Act
        var send = () => services.GetRequiredService<ITelegramPanel>().SendAsync(TestChats.Owner, "меню", InlineKeyboard.Empty, Ct);

        // Assert
        await Assert.ThrowsAsync<ApiRequestException>(send);
        Assert.Single(telegram.SendMessage.Requests());
    }
}
