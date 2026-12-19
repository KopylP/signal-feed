using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PostAgent.IntegrationTests.TelegramApi;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using Telegram.Bot.Exceptions;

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

    private ServiceProvider Services()
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IOptions<AgentOptions>>(Options.Create(OptionsFactory.Valid(o => o.TelegramBotToken = TelegramBotApiStub.Token)));
        services.AddNotifications();
        services.AddSingleton(ChatResolverFactory.For(TestChats.Owner));
        services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(telegram.CreateHandler));
        return services.BuildServiceProvider();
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
