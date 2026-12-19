using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PostAgent.Pairing;
using PostAgent.Shared.Notifications;
using PostAgent.TestKit;
using PostAgent.Webhook;
using Telegram.Bot.Types;

namespace PostAgent.UnitTests.Webhook;

public sealed class TelegramWebhookTests
{
    private const string Secret = "webhook_secret-token";
    private const string Key = "pairing-key-0123456789";

    // Updates as Telegram posts them.
    private const string TextUpdate = """{"update_id":7,"message":{"message_id":2,"date":1700000000,"chat":{"id":42,"type":"private"},"text":"Розкажи більше"}}""";
    private const string CallbackUpdate =
        """{"update_id":2,"callback_query":{"id":"cb1","from":{"id":42,"is_bot":false,"first_name":"x"},"chat_instance":"1","data":"m","message":{"message_id":7,"date":1700000000,"chat":{"id":42,"type":"private"}}}}""";
    private const string EditedUpdate = """{"update_id":4,"edited_message":{"message_id":1,"date":1700000000,"chat":{"id":42,"type":"private"},"text":"x"}}""";

    private readonly Mock<IIncomingMessageHandler> _first = Handler(claims: true);
    private readonly Mock<IIncomingMessageHandler> _second = Handler(claims: true);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Mock<IIncomingMessageHandler> Handler(bool claims)
    {
        var handler = new Mock<IIncomingMessageHandler>();
        handler.Setup(h => h.HandleAsync(It.IsAny<Update>(), It.IsAny<CancellationToken>())).ReturnsAsync(claims);
        return handler;
    }

    private static IOptions<PostAgent.Shared.Settings.AgentOptions> Settings() =>
        Options.Create(OptionsFactory.Valid(o =>
        {
            o.TelegramWebhookSecret = Secret;
            o.TelegramPairingKey = Key;
        }));

    private TelegramWebhook Webhook(params IIncomingMessageHandler[] handlers) =>
        new(handlers.Length > 0 ? handlers : [_first.Object, _second.Object], Settings(), NullLogger<TelegramWebhook>.Instance);

    private static MemoryStream Body(string text) => new(Encoding.UTF8.GetBytes(text));

    private static IReadOnlyList<Update> Offered(Mock<IIncomingMessageHandler> handler) =>
        handler.Invocations.Select(i => (Update)i.Arguments[0]).ToList();

    [Fact]
    public async Task HandleAsync_WhenMessageArrives_OffersParsedUpdateToFirstHandler()
    {
        // Act
        var status = await Webhook().HandleAsync(Secret, Body(TextUpdate), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, status);
        var update = Assert.Single(Offered(_first));
        Assert.Equal(7, update.Id);
        Assert.Equal("Розкажи більше", update.Message?.Text);
    }

    [Fact]
    public async Task HandleAsync_WhenButtonIsPressed_OffersCallbackToHandlers()
    {
        // Act
        await Webhook().HandleAsync(Secret, Body(CallbackUpdate), Ct);

        // Assert
        Assert.Equal("cb1", Assert.Single(Offered(_first)).CallbackQuery?.Id);
    }

    [Fact]
    public async Task HandleAsync_WhenHandlerClaimsUpdate_StopsThere()
    {
        // Act
        await Webhook().HandleAsync(Secret, Body(TextUpdate), Ct);

        // Assert
        _second.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_WhenHandlerDoesNotClaimUpdate_OffersItToNext()
    {
        // Arrange
        var passing = Handler(claims: false);

        // Act
        await Webhook(passing.Object, _second.Object).HandleAsync(Secret, Body(TextUpdate), Ct);

        // Assert
        Assert.Single(Offered(passing));
        Assert.Single(Offered(_second));
    }

    [Theory]
    [InlineData("/start wrong-key")]
    [InlineData("/start")]
    public async Task HandleAsync_WhenStartArrives_PairingClaimsItBeforeOtherHandlers(string text)
    {
        // Pairing is registered first and claims every /start, bound or not.
        // Arrange
        var pairing = new PairingInbox(new Mock<IChatBindingStore>().Object, new Mock<ITelegramNotifier>().Object, Settings(), NullLogger<PairingInbox>.Instance);
        var update = TextUpdate.Replace("Розкажи більше", text, StringComparison.Ordinal);

        // Act
        await Webhook(pairing, _second.Object).HandleAsync(Secret, Body(update), Ct);

        // Assert
        _second.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_WhenUpdateIsNeitherMessageNorCallback_IgnoresIt()
    {
        // Act
        var status = await Webhook().HandleAsync(Secret, Body(EditedUpdate), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, status);
        _first.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wrong")]
    public async Task HandleAsync_WhenSecretIsMissingOrWrong_RejectsWithoutHandling(string? token)
    {
        // Act
        var status = await Webhook().HandleAsync(token, Body(TextUpdate), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, status);
        _first.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_WhenSecretIsWrong_DoesNotReadBody()
    {
        // Act
        var status = await Webhook().HandleAsync("wrong", new UnreadableStream(), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    [Fact]
    public async Task HandleAsync_WhenBodyIsExactlyAtLimit_HandlesIt()
    {
        // Arrange
        var padded = TextUpdate + new string(' ', TelegramWebhook.MaxBodyBytes - Encoding.UTF8.GetByteCount(TextUpdate));

        // Act
        var status = await Webhook().HandleAsync(Secret, Body(padded), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Single(Offered(_first));
    }

    [Fact]
    public async Task HandleAsync_WhenBodyIsOverLimit_RejectsWithoutParsing()
    {
        // Act
        var status = await Webhook().HandleAsync(Secret, new MemoryStream(new byte[TelegramWebhook.MaxBodyBytes + 1]), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, status);
        _first.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_WhenBodyStartsWithByteOrderMark_StillReadsIt()
    {
        // Act
        var status = await Webhook().HandleAsync(Secret, new MemoryStream([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(TextUpdate)]), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Single(Offered(_first));
    }

    [Fact]
    public async Task HandleAsync_WhenBodyIsNotUpdate_ReturnsBadRequest()
    {
        // Act
        var status = await Webhook().HandleAsync(Secret, Body("not json"), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, status);
    }

    [Fact]
    public async Task HandleAsync_WhenHandlerFails_AnswersOkSoTelegramDoesNotResend()
    {
        // Arrange
        _first.Setup(h => h.HandleAsync(It.IsAny<Update>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("storage is down"));

        // Act
        var status = await Webhook().HandleAsync(Secret, Body(TextUpdate), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, status);
    }

    [Fact]
    public async Task HandleAsync_WhenHandlerIsCancelled_Rethrows()
    {
        // Arrange
        _first.Setup(h => h.HandleAsync(It.IsAny<Update>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());

        // Act
        var error = await Record.ExceptionAsync(() => Webhook().HandleAsync(Secret, Body(TextUpdate), Ct));

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(error);
    }

    private sealed class UnreadableStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The body must not be read before the secret is checked.");
    }
}
