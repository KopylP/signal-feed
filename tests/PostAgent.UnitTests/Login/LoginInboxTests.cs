using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Login;
using PostAgent.Shared.Notifications;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;
using Telegram.Bot.Types.Enums;

namespace PostAgent.UnitTests.Login;

public sealed class LoginInboxTests
{
    private static readonly long Owner = TestChats.Owner;

    private readonly Mock<ILoginAttemptStore> _attempts = new();
    private readonly Mock<ILoginQueue> _queue = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();
    private readonly FakeTimeProvider _time = new(TestClock.Now);

    public LoginInboxTests() =>
        _attempts.Setup(a => a.TryStartAsync(It.IsAny<LoginAttempt>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private LoginInbox Inbox() =>
        new(ChatResolverFactory.For(Owner), _attempts.Object, _queue.Object, _notifier.Object, _time, NullLogger<LoginInbox>.Instance);

    private IReadOnlyList<LoginAttempt> Started() =>
        _attempts.Invocations.Where(i => i.Method.Name == nameof(ILoginAttemptStore.TryStartAsync)).Select(i => i.Argument<LoginAttempt>(0)).ToList();

    [Fact]
    public async Task HandleAsync_WhenBoundPrivateChatSendsLogin_StartsAttemptQueuesSignInAndSaysSo()
    {
        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Text("/login"), Ct);

        // Assert
        Assert.True(handled);
        var attempt = Assert.Single(Started());
        Assert.Equal(Owner, attempt.ChatId);
        Assert.Equal(TestClock.Now + LoginInbox.AttemptLifetime, attempt.ExpiresAt);
        Assert.True(attempt.Id.Length >= 40);
        _attempts.Verify(a => a.TryStartAsync(attempt, TestClock.Now, It.IsAny<CancellationToken>()), Times.Once);
        _queue.Verify(q => q.EnqueueAsync(new LoginRequest(attempt.Id, Owner), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal([(Owner, LoginTexts.Starting)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenLoginIsSentTwice_GivesEachAttemptNewId()
    {
        // Arrange
        var inbox = Inbox();
        await inbox.HandleAsync(TelegramUpdateFactory.Text("/login"), Ct);

        // Act
        await inbox.HandleAsync(TelegramUpdateFactory.Text("/login", updateId: 2), Ct);

        // Assert
        var started = Started();
        Assert.Equal(2, started.Count);
        Assert.NotEqual(started[0].Id, started[1].Id);
    }

    [Theory]
    [InlineData(false, ChatType.Private)] // a chat that is not bound
    [InlineData(true, ChatType.Group)]    // the bound id, but a group
    public async Task HandleAsync_WhenChatMayNotSignIn_HandlesItSilently(bool fromOwner, ChatType type)
    {
        // The bot is not an oracle for who may sign in.
        // Arrange
        var chatId = fromOwner ? Owner : TestChats.Other();

        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Text("/login", chatId, type), Ct);

        // Assert
        Assert.True(handled);
        Assert.Empty(Started());
        _queue.VerifyNoOtherCalls();
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_WhenSignInIsAlreadyRunning_SaysSoAndQueuesNothing()
    {
        // Arrange
        _attempts.Setup(a => a.TryStartAsync(It.IsAny<LoginAttempt>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        await Inbox().HandleAsync(TelegramUpdateFactory.Text("/login"), Ct);

        // Assert
        _queue.VerifyNoOtherCalls();
        Assert.Equal([(Owner, LoginTexts.InProgress)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenMessageIsAnotherCommand_LeavesItToNextHandlers()
    {
        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Text("/settings"), Ct);

        // Assert
        Assert.False(handled);
        Assert.Empty(Started());
    }

    [Fact]
    public async Task HandleAsync_WhenUpdateIsButtonPress_LeavesItToNextHandlers()
    {
        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Callback("x"), Ct);

        // Assert
        Assert.False(handled);
    }

    [Fact]
    public async Task HandleAsync_WhenSignInCannotBeQueued_RemovesAttemptAndRethrows()
    {
        // Without a queued worker the attempt would block the next /login until it expires.
        // Arrange
        _queue.Setup(q => q.EnqueueAsync(It.IsAny<LoginRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("queue down"));

        // Act
        var error = await Record.ExceptionAsync(() => Inbox().HandleAsync(TelegramUpdateFactory.Text("/login"), Ct));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        _attempts.Verify(a => a.DeleteAsync(Assert.Single(Started()).Id, It.IsAny<CancellationToken>()), Times.Once);
        _notifier.VerifyNoOtherCalls();
    }
}
