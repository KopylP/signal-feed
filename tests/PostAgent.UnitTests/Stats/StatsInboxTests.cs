using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Stats;
using PostAgent.Stats;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;
using Telegram.Bot.Types.Enums;

namespace PostAgent.UnitTests.Stats;

// TestClock.Now is 2026-11-24: "/stats 3" covers the 22nd to the 24th.
public sealed class StatsInboxTests
{
    private static readonly long Owner = TestChats.Owner;

    private readonly Mock<IDailyStatsStore> _store = new();
    private readonly Mock<IUsageStore> _usage = new();
    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();

    public StatsInboxTests()
    {
        SetupStored();
        _usage.Setup(u => u.LoadAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _posts.SetupRecentPosts();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void SetupStored(params DailyStats[] days) =>
        _store.Setup(s => s.LoadAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ReturnsAsync(days);

    private static DailyStats Stored(string day, int collected = 100) =>
        new(day, collected, collected, 10, 0, 5.0, [new("chan", 10, 6.0, 5)], [new("google", 4, 6.0)], []);

    private StatsInbox Inbox() => new(ChatResolverFactory.For(Owner), _store.Object, _usage.Object, _posts.Object, _notifier.Object,
        EffectiveOptionsFactory.From(OptionsFactory.Valid()).Object, new FakeTimeProvider(TestClock.Now), NullLogger<StatsInbox>.Instance);

    private string Reply() => Assert.Single(_notifier.Replies()).Html;

    [Fact]
    public async Task HandleAsync_WhenDaysAreStored_AnswersAskingChatWithDaysAndTokens()
    {
        // Arrange
        SetupStored(Stored("2026-11-22"), Stored("2026-11-23"));
        _usage.Setup(u => u.LoadAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new UsageDay("2026-11-23", "chat", 3, 1000, 100)]);

        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Text("/stats"), Ct);

        // Assert
        Assert.True(handled);
        var (chat, html) = Assert.Single(_notifier.Replies());
        Assert.Equal(Owner, chat);
        Assert.Contains("Постів 200", html);
        Assert.Contains("@chan", html);
        Assert.Contains("чат: 1.0K / 100, 3", html);
    }

    [Fact]
    public async Task HandleAsync_WhenDaysAreAsked_LoadsThoseDaysAndTokensOfAtMostThirtyDays()
    {
        // The usage is kept for 30 days only.
        // Act
        await Inbox().HandleAsync(TelegramUpdateFactory.Text("/stats 90"), Ct);

        // Assert
        _store.Verify(s => s.LoadAsync(new DateOnly(2026, 8, 27), new DateOnly(2026, 11, 24), It.IsAny<CancellationToken>()), Times.Once);
        _usage.Verify(u => u.LoadAsync(new DateOnly(2026, 10, 26), new DateOnly(2026, 11, 24), It.IsAny<CancellationToken>()), Times.Once);
        _posts.Verify(p => p.GetSinceAsync(new DateTimeOffset(2026, 8, 27, 0, 0, 0, TimeSpan.Zero), TestClock.Now, PostFields.Metadata, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenDayInPostsHasNoSummary_SummarizesItOnTheSpot()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored("a", score: 9), PostFactory.Scored("b", score: 3));

        // Act
        await Inbox().HandleAsync(TelegramUpdateFactory.Text("/stats"), Ct);

        // Assert
        Assert.Contains("Постів 2", Reply());
    }

    [Fact]
    public async Task HandleAsync_WhenDayIsStoredAndInPosts_UsesStoredSummary()
    {
        // Arrange
        SetupStored(Stored(PostEntity.PartitionFor(TestClock.Now), collected: 500));
        _posts.SetupRecentPosts(PostFactory.Scored("a", score: 9));

        // Act
        await Inbox().HandleAsync(TelegramUpdateFactory.Text("/stats"), Ct);

        // Assert
        Assert.Contains("Постів 500", Reply());
    }

    [Fact]
    public async Task HandleAsync_WhenNothingIsStoredYet_SaysSo()
    {
        // Act
        await Inbox().HandleAsync(TelegramUpdateFactory.Text("/stats 3"), Ct);

        // Assert
        Assert.Equal(StatsMessage.Empty(3), Reply());
    }

    [Fact]
    public async Task HandleAsync_WhenStoreFails_SaysStatisticsFailed()
    {
        // Arrange
        _store.Setup(s => s.LoadAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("storage is down"));

        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Text("/stats"), Ct);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatsTexts.Failed, Reply());
    }

    [Theory]
    [InlineData("/stats 0")]
    [InlineData("/stats 91")]
    [InlineData("/stats abc")]
    [InlineData("/stats -1")]
    public async Task HandleAsync_WhenNumberOfDaysIsUnreadable_AnswersWithUsage(string text)
    {
        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Text(text), Ct);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatsMessage.Usage, Reply());
    }

    [Theory]
    [InlineData("/STATS@my_bot 7")]
    [InlineData("  /stats  ")]
    public async Task HandleAsync_WhenCommandHasBotNameOrSpaces_HandlesIt(string text)
    {
        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Text(text), Ct);

        // Assert
        Assert.True(handled);
    }

    [Theory]
    [InlineData("привіт")]
    [InlineData("/statsx")]
    [InlineData("/digest")]
    public async Task HandleAsync_WhenTextIsNotStats_LeavesItToOthers(string text)
    {
        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Text(text), Ct);

        // Assert
        Assert.False(handled);
    }

    [Theory]
    [InlineData(false, ChatType.Private)] // a chat that is not bound
    [InlineData(true, ChatType.Group)]    // the bound id, but a group
    public async Task HandleAsync_WhenChatIsNotServed_LeavesItToOthers(bool fromOwner, ChatType type)
    {
        // Arrange
        var chatId = fromOwner ? Owner : TestChats.Other();

        // Act
        var handled = await Inbox().HandleAsync(TelegramUpdateFactory.Text("/stats", chatId, type), Ct);

        // Assert
        Assert.False(handled);
        _notifier.VerifyNoOtherCalls();
    }
}
