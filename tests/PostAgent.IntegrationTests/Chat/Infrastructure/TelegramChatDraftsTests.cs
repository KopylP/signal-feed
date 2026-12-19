using System.Net;
using Microsoft.Extensions.Options;
using PostAgent.Chat.Infrastructure;
using PostAgent.IntegrationTests.TelegramApi;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Chat.Infrastructure;

[Collection(TelegramApiCollection.Name)]
public sealed class TelegramChatDraftsTests(TelegramBotApiStub telegram) : IAsyncLifetime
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

    private TelegramChatDrafts Drafts() =>
        new(telegram.CreateHttpClient(), Options.Create(OptionsFactory.Valid(o => o.TelegramBotToken = TelegramBotApiStub.Token)));

    [Fact]
    public async Task SendAsync_Always_SendsPlainTextDraftToChat()
    {
        // Arrange
        telegram.SendMessageDraft.Responds("Responses/Telegram/sendMessageDraft.ok.json");

        // Act
        await Drafts().SendAsync(TestChats.Owner, 7, "Зараз <b>гляну</b>", Ct);

        // Assert
        var request = Assert.Single(telegram.SendMessageDraft.Requests());
        Assert.Equal(TestChats.Owner, request.GetProperty("chat_id").GetInt64());
        Assert.Equal(7, request.GetProperty("draft_id").GetInt64());
        Assert.Equal("Зараз <b>гляну</b>", request.GetProperty("text").GetString());
        Assert.False(request.TryGetProperty("parse_mode", out _));
    }

    [Fact]
    public async Task SendAsync_WhenTelegramAsksToWait_ThrowsWithoutRetry()
    {
        // A draft is awaited by the model loop: a retry that waits out the limit would slow the answer.
        // Arrange
        telegram.SendMessageDraft.Responds("Responses/Telegram/sendMessageDraft.too-many-requests.json", HttpStatusCode.TooManyRequests);

        // Act
        var error = await Record.ExceptionAsync(() => Drafts().SendAsync(TestChats.Owner, 7, "текст", Ct));

        // Assert
        Assert.NotNull(error);
        Assert.Single(telegram.SendMessageDraft.Requests());
    }
}
