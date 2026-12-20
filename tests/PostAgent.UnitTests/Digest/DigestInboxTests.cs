using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Digest;
using PostAgent.Shared.Notifications;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;
using Telegram.Bot.Types.Enums;

namespace PostAgent.UnitTests.Digest;

public sealed class DigestInboxTests
{
    private static readonly long StrangerChat = TestChats.Other();

    private readonly Mock<IDigestRequestQueue> _queue = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();

    [Fact]
    public async Task HandleAsync_WhenCommandHasNoArguments_QueuesLastDayAndSaysItIsPreparing()
    {
        // Arrange
        var inbox = CreateInbox();

        // Act
        var handled = await inbox.HandleAsync(TelegramUpdateFactory.Text("/digest"), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        _queue.Verify(q => q.EnqueueAsync(
            new DigestRequest(TestChats.Owner, TestClock.Now.AddHours(-24), TestClock.Now), It.IsAny<CancellationToken>()), Times.Once);
        var (chatId, html) = Assert.Single(_notifier.Replies());
        Assert.Equal(TestChats.Owner, chatId);
        Assert.StartsWith("⏳ Готую дайджест", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/digest 6")]
    [InlineData("/DIGEST@my_bot 6")]
    [InlineData("  /digest   6h  ")]
    public async Task HandleAsync_WhenCommandHasArgumentsOrBotName_QueuesThatPeriod(string text)
    {
        // Arrange
        var inbox = CreateInbox();

        // Act
        await inbox.HandleAsync(TelegramUpdateFactory.Text(text), TestContext.Current.CancellationToken);

        // Assert
        _queue.Verify(q => q.EnqueueAsync(
            It.Is<DigestRequest>(r => r.Since == TestClock.Now.AddHours(-6)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("/digest nonsense")]
    [InlineData("/digest 0")]
    public async Task HandleAsync_WhenPeriodIsUnreadable_RepliesWithUsageAndQueuesNothing(string text)
    {
        // Arrange
        var inbox = CreateInbox();

        // Act
        var handled = await inbox.HandleAsync(TelegramUpdateFactory.Text(text), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        _queue.VerifyNoOtherCalls();
        _notifier.Verify(n => n.SendToAsync(TestChats.Owner, DigestTexts.Usage, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("привіт")]
    [InlineData("/clear")]
    [InlineData("/digestive")]
    [InlineData("/settings digest")]
    public async Task HandleAsync_WhenTextIsNotDigestCommand_LeavesItToOthers(string text)
    {
        // Arrange
        var inbox = CreateInbox();

        // Act
        var handled = await inbox.HandleAsync(TelegramUpdateFactory.Text(text), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(handled);
        _queue.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(false, ChatType.Private)] // a chat that is not bound
    [InlineData(true, ChatType.Group)]    // the bound id, but a group
    public async Task HandleAsync_WhenChatIsNotBoundOrIsGroup_LeavesItToOthers(bool fromOwner, ChatType type)
    {
        // Arrange
        var chatId = fromOwner ? TestChats.Owner : StrangerChat;
        var inbox = CreateInbox();

        // Act
        var handled = await inbox.HandleAsync(TelegramUpdateFactory.Text("/digest", chatId, type), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(handled);
        _queue.VerifyNoOtherCalls();
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_WhenQueueFails_HandlesCommandWithoutReplyOrThrow()
    {
        // Arrange
        _queue.Setup(q => q.EnqueueAsync(It.IsAny<DigestRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("queue is down"));
        var inbox = CreateInbox();

        // Act
        var handled = await inbox.HandleAsync(TelegramUpdateFactory.Text("/digest"), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        _notifier.VerifyNoOtherCalls();
    }

    private DigestInbox CreateInbox() => new(
        ChatResolverFactory.For(TestChats.Owner),
        _queue.Object,
        _notifier.Object,
        EffectiveOptionsFactory.From(OptionsFactory.Default(o => o.TimeZone = "UTC")).Object,
        new FakeTimeProvider(TestClock.Now),
        NullLogger<DigestInbox>.Instance);
}
