using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PostAgent.IntegrationTests.TelegramApi;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Notifications.Infrastructure;
using PostAgent.TestKit;
using Telegram.Bot.Exceptions;

namespace PostAgent.IntegrationTests.Shared.Notifications.Infrastructure;

[Collection(TelegramApiCollection.Name)]
public sealed class TelegramPanelTests(TelegramBotApiStub telegram) : IAsyncLifetime
{
    private const int MenuMessage = 7;

    private static readonly InlineKeyboard Keyboard = new([[new KeyboardButton("Назад", "m")]]);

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

    private TelegramPanel Panel() =>
        new(telegram.CreateHttpClient(), Options.Create(OptionsFactory.Valid(o => o.TelegramBotToken = TelegramBotApiStub.Token)), NullLogger<TelegramPanel>.Instance);

    [Fact]
    public async Task SendAsync_Always_SendsHtmlWithButtonsAndReturnsMessageId()
    {
        // Arrange
        telegram.SendMessage.Responds("Responses/Telegram/sendMessage.ok.json");

        // Act
        var messageId = await Panel().SendAsync(TestChats.Owner, "<b>Налаштування</b>", Keyboard, Ct);

        // Assert
        Assert.Equal(1, messageId);
        var request = Assert.Single(telegram.SendMessage.Requests());
        Assert.Equal("html", request.GetProperty("parse_mode").GetString()?.ToLowerInvariant());
        Assert.Equal("m", request.GetProperty("reply_markup").GetProperty("inline_keyboard")[0][0].GetProperty("callback_data").GetString());
        Assert.True(request.GetProperty("link_preview_options").GetProperty("is_disabled").GetBoolean());
    }

    [Fact]
    public async Task EditAsync_Always_EditsMessageInPlace()
    {
        // Arrange
        telegram.EditMessageText.Responds("Responses/Telegram/editMessageText.ok.json");

        // Act
        await Panel().EditAsync(TestChats.Owner, MenuMessage, "<b>Налаштування</b>", Keyboard, Ct);

        // Assert
        var request = Assert.Single(telegram.EditMessageText.Requests());
        Assert.Equal((TestChats.Owner, MenuMessage), (request.GetProperty("chat_id").GetInt64(), request.GetProperty("message_id").GetInt32()));
    }

    [Fact]
    public async Task EditAsync_WhenMessageIsNotModified_DoesNotThrow()
    {
        // A second press of the same button shows the same screen.
        // Arrange
        telegram.EditMessageText.Responds("Responses/Telegram/editMessageText.not-modified.json", HttpStatusCode.BadRequest);

        // Act
        var edit = () => Panel().EditAsync(TestChats.Owner, MenuMessage, "<b>Налаштування</b>", Keyboard, Ct);

        // Assert
        Assert.Null(await Record.ExceptionAsync(edit));
    }

    [Fact]
    public async Task EditAsync_WhenMessageIsGone_Throws()
    {
        // The menu then sends the screen as a new message.
        // Arrange
        telegram.EditMessageText.Responds("Responses/Telegram/editMessageText.not-found.json", HttpStatusCode.BadRequest);

        // Act
        var edit = () => Panel().EditAsync(TestChats.Owner, MenuMessage, "<b>Налаштування</b>", Keyboard, Ct);

        // Assert
        await Assert.ThrowsAsync<ApiRequestException>(edit);
    }

    [Fact]
    public async Task AnswerCallbackAsync_Always_AnswersQuery()
    {
        // Arrange
        telegram.AnswerCallbackQuery.Responds("Responses/Telegram/answerCallbackQuery.ok.json");

        // Act
        await Panel().AnswerCallbackAsync("cb1", null, Ct);

        // Assert
        Assert.Equal("cb1", Assert.Single(telegram.AnswerCallbackQuery.Requests()).GetProperty("callback_query_id").GetString());
    }

    [Fact]
    public async Task AnswerCallbackAsync_WhenQueryIsTooOld_DoesNotThrow()
    {
        // Arrange
        telegram.AnswerCallbackQuery.Responds("Responses/Telegram/answerCallbackQuery.too-old.json", HttpStatusCode.BadRequest);

        // Act
        var answer = () => Panel().AnswerCallbackAsync("cb1", null, Ct);

        // Assert
        Assert.Null(await Record.ExceptionAsync(answer));
    }
}
