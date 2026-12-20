using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PostAgent.Pairing;
using PostAgent.Shared.Notifications;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace PostAgent.UnitTests.Pairing;

// Whether a chat is added, already bound or over the limit is decided by the binding store (its integration test); this tests what the inbox does with it.
public sealed class PairingInboxTests
{
    private static readonly string Key = Any.String("pairing-key-");
    private static readonly long Owner = TestChats.Owner;
    private const int MaxChats = 5;

    private readonly Mock<IChatBindingStore> _store = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();
    private long _configuredChat;

    public PairingInboxTests() => SetupBind(BindResult.Added);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void SetupBind(BindResult result) =>
        _store.Setup(s => s.TryBindAsync(It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);

    private PairingInbox Inbox() => new(_store.Object, _notifier.Object,
        Options.Create(OptionsFactory.Valid(o =>
        {
            o.TelegramPairingKey = Key;
            o.TelegramChatId = _configuredChat;
            o.TelegramMaxChats = MaxChats;
        })),
        NullLogger<PairingInbox>.Instance);

    private static Update Start(string? key = null, long? chatId = null, ChatType type = ChatType.Private) =>
        TelegramUpdateFactory.Text($"/start {key ?? Key}", chatId ?? Owner, type);

    private void VerifyNothingBound() => _store.Verify(s => s.TryBindAsync(It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);

    [Theory]
    [InlineData(BindResult.Added, PairingMessage.Paired)]
    [InlineData(BindResult.AlreadyBound, PairingMessage.AlreadyPaired)]
    [InlineData(BindResult.Full, PairingMessage.Full)]
    public async Task HandleAsync_WhenKeyMatches_BindsChatUpToLimitAndTellsResult(BindResult result, string reply)
    {
        // Arrange
        SetupBind(result);

        // Act
        var claimed = await Inbox().HandleAsync(Start(), Ct);

        // Assert
        Assert.True(claimed);
        _store.Verify(s => s.TryBindAsync(Owner, MaxChats, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal([(Owner, reply)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenKeyIsWrong_ClaimsStartButBindsAndSaysNothing()
    {
        // The bot is not an oracle for guessing the key.
        // Act
        var claimed = await Inbox().HandleAsync(Start(key: Any.String("guess")), Ct);

        // Assert
        Assert.True(claimed);
        VerifyNothingBound();
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_WhenStartHasNoKey_BindsNothing()
    {
        // Act
        var claimed = await Inbox().HandleAsync(TelegramUpdateFactory.Text("/start"), Ct);

        // Assert
        Assert.True(claimed);
        VerifyNothingBound();
    }

    [Theory]
    [InlineData(ChatType.Group)]
    [InlineData(ChatType.Supergroup)]
    [InlineData(ChatType.Channel)]
    public async Task HandleAsync_WhenChatIsNotPrivate_BindsNothing(ChatType type)
    {
        // Act
        await Inbox().HandleAsync(Start(chatId: -100, type: type), Ct);

        // Assert
        VerifyNothingBound();
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_WhenChatIdIsConfigured_IgnoresPairing()
    {
        // Arrange
        _configuredChat = 7;

        // Act
        await Inbox().HandleAsync(Start(), Ct);

        // Assert
        VerifyNothingBound();
        _notifier.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("/settings")]
    [InlineData(null)]
    public async Task HandleAsync_WhenMessageIsNotStart_LeavesItToNextHandler(string? text)
    {
        // Act
        var claimed = await Inbox().HandleAsync(TelegramUpdateFactory.Text(text), Ct);

        // Assert
        Assert.False(claimed);
        VerifyNothingBound();
    }

    [Fact]
    public async Task HandleAsync_WhenUpdateHasNoMessage_LeavesItToNextHandler()
    {
        // Act
        var claimed = await Inbox().HandleAsync(new Update(), Ct);

        // Assert
        Assert.False(claimed);
    }
}
