using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PostAgent.IntegrationTests.TelegramApi;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Notifications.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Shared.Notifications.Infrastructure;

[Collection(TelegramApiCollection.Name)]
public sealed class TelegramNotifierTests(TelegramBotApiStub telegram) : IAsyncLifetime
{
    private const long OtherChat = 43;

    public ValueTask InitializeAsync()
    {
        telegram.Reset();
        telegram.SendMessage.Responds("Responses/Telegram/sendMessage.ok.json");
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        telegram.VerifyEveryRequestWasStubbed();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SendAsync_WhenSeveralChatsAreBound_SendsToEveryChat()
    {
        // Arrange
        var notifier = CreateNotifier(TestChats.Owner, OtherChat);

        // Act
        await notifier.SendAsync("дайджест", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([TestChats.Owner, OtherChat], telegram.SendMessage.ChatIds());
    }

    [Fact]
    public async Task SendAsync_WhenOneChatBlockedTheBot_StillDeliversToTheOthers()
    {
        // Arrange
        telegram.SendMessage.ForChat(TestChats.Owner).Responds("Responses/Telegram/sendMessage.blocked.json", HttpStatusCode.Forbidden);
        var notifier = CreateNotifier(TestChats.Owner, OtherChat);

        // Act
        await notifier.SendAsync("дайджест", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([TestChats.Owner, OtherChat], telegram.SendMessage.ChatIds());
    }

    [Fact]
    public async Task SendAsync_WhenNoChatReceivedTheMessage_Throws()
    {
        // Arrange
        telegram.SendMessage.ForChat(TestChats.Owner).Responds("Responses/Telegram/sendMessage.blocked.json", HttpStatusCode.Forbidden);
        var notifier = CreateNotifier(TestChats.Owner);

        // Act
        var send = () => notifier.SendAsync("дайджест", TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAnyAsync<Exception>(send);
    }

    [Fact]
    public async Task SendAsync_WhenNoChatIsBound_ThrowsWithPairingHint()
    {
        // Arrange
        var notifier = CreateNotifier();

        // Act
        var send = () => notifier.SendAsync("дайджест", TestContext.Current.CancellationToken);

        // Assert
        var error = await Assert.ThrowsAsync<InvalidOperationException>(send);
        Assert.Contains("/start", error.Message, StringComparison.Ordinal);
        Assert.Empty(telegram.SendMessage.ChatIds());
    }

    [Fact]
    public async Task SendAsync_Always_SendsHtmlWithoutLinkPreview()
    {
        // Arrange
        var notifier = CreateNotifier(TestChats.Owner);

        // Act
        await notifier.SendAsync("<b>дайджест</b>", TestContext.Current.CancellationToken);

        // Assert
        var request = Assert.Single(telegram.SendMessage.Requests());
        Assert.Equal("<b>дайджест</b>", request.GetProperty("text").GetString());
        Assert.Equal("HTML", request.GetProperty("parse_mode").GetString(), ignoreCase: true);
        Assert.True(request.GetProperty("link_preview_options").GetProperty("is_disabled").GetBoolean());
    }

    [Fact]
    public async Task SendToAsync_WhenSeveralChatsAreBound_SendsOnlyToThatChat()
    {
        // Arrange
        var notifier = CreateNotifier(TestChats.Owner, OtherChat);

        // Act
        await notifier.SendToAsync(OtherChat, "відповідь", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([OtherChat], telegram.SendMessage.ChatIds());
    }

    [Fact]
    public async Task SendToAsync_WithReplyKeyboard_SendsOneTimeKeyboardWithEveryChoice()
    {
        // Arrange
        var notifier = CreateNotifier(TestChats.Owner, OtherChat);

        // Act
        await notifier.SendToAsync(OtherChat, "Яке джерело?", ReplyKeyboard.Of(["@one", "@two"]), TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.Single(telegram.SendMessage.Requests()).GetProperty("reply_markup");
        var choices = markup.GetProperty("keyboard").EnumerateArray().SelectMany(row => row.EnumerateArray()).Select(b => b.GetProperty("text").GetString());
        Assert.Equal(["@one", "@two"], choices);
        Assert.True(markup.GetProperty("one_time_keyboard").GetBoolean());
    }

    private TelegramNotifier CreateNotifier(params long[] boundChats) => new(
        telegram.CreateHttpClient(),
        Options.Create(OptionsFactory.Default(o => o.TelegramBotToken = TelegramBotApiStub.Token)),
        ChatResolverFactory.For(boundChats),
        new FakeTimeProvider(TestClock.Now),
        NullLogger<TelegramNotifier>.Instance);
}
