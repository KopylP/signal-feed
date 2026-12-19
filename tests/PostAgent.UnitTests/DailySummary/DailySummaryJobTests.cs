using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.DailySummary;
using PostAgent.Shared.Cleanup;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Stats;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.DailySummary;

// TestClock.Now is 2026-11-24 08:00 UTC: today is the 24th and yesterday the 23rd.
public sealed class DailySummaryJobTests
{
    private static readonly CleanupRequest ThroughYesterday = CleanupRequest.For(new DateOnly(2026, 11, 23));

    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<IDailyStatsStore> _store = new();
    private readonly Mock<ICleanupRequestQueue> _cleanup = new();

    public DailySummaryJobTests()
    {
        _posts.SetupRecentPosts();
        _store.Setup(s => s.LoadAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DailySummaryJob Job() => new(_posts.Object, _store.Object, _cleanup.Object, EffectiveOptionsFactory.From(OptionsFactory.Valid()).Object,
        new FakeTimeProvider(TestClock.Now), NullLogger<DailySummaryJob>.Instance);

    private IReadOnlyList<DailyStats> Saved() =>
        _store.Invocations.Where(i => i.Method.Name == nameof(IDailyStatsStore.SaveAsync)).Select(i => (DailyStats)i.Arguments[0]).ToList();

    private void SetupStoredSummary(string day, int collected) =>
        _store.Setup(s => s.LoadAsync(DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new DailyStats(day, collected, collected, 0, 0, 5, [], [], [])]);

    [Fact]
    public async Task RunAsync_WhenPostsSpanSeveralDays_SummarizesEveryFinishedDayButNotToday()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored("today", hoursAgo: 1), PostFactory.Scored("yesterday", hoursAgo: 12), PostFactory.Scored("before", hoursAgo: 36));

        // Act
        await Job().RunAsync(Ct);

        // Assert
        var saved = Saved();
        Assert.Equal(["2026-11-22", "2026-11-23"], saved.Select(s => s.Day));
        Assert.Equal(1, saved[1].Collected);
    }

    [Fact]
    public async Task RunAsync_Always_ReadsEveryStoredPostWithoutTextAndVectors()
    {
        // A held-back cleanup leaves days older than the retention: they get their summary too.
        // Act
        await Job().RunAsync(Ct);

        // Assert
        _posts.Verify(p => p.GetSinceAsync(DateTimeOffset.UnixEpoch, TestClock.Now, PostFields.Metadata, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_AfterWritingSummaries_RequestsCleanupThroughYesterday()
    {
        // No post may be deleted before its day has a summary.
        // Arrange
        var order = new CallOrder();
        _posts.SetupRecentPosts(PostFactory.Scored("yesterday", hoursAgo: 12));
        _store.Setup(s => s.SaveAsync(It.IsAny<DailyStats>(), It.IsAny<CancellationToken>())).Callback(() => order.Add("save")).Returns(Task.CompletedTask);
        _cleanup.Setup(c => c.EnqueueAsync(It.IsAny<CleanupRequest>(), It.IsAny<CancellationToken>())).Callback(() => order.Add("cleanup")).Returns(Task.CompletedTask);

        // Act
        await Job().RunAsync(Ct);

        // Assert
        Assert.Equal(["save", "cleanup"], order.Calls);
        _cleanup.Verify(c => c.EnqueueAsync(ThroughYesterday, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WhenThereAreNoPosts_StillRequestsCleanup()
    {
        // Act
        await Job().RunAsync(Ct);

        // Assert
        _cleanup.Verify(c => c.EnqueueAsync(ThroughYesterday, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WhenStoreFails_FailsAndRequestsNoCleanup()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored("yesterday", hoursAgo: 12));
        _store.Setup(s => s.SaveAsync(It.IsAny<DailyStats>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("storage is down"));

        // Act
        var error = await Record.ExceptionAsync(() => Job().RunAsync(Ct));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        _cleanup.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RunAsync_WhenStoredSummaryIsFuller_KeepsIt()
    {
        // A day half-deleted by a failed cleanup gives a smaller summary than the stored one.
        // Arrange
        SetupStoredSummary("2026-11-23", collected: 10);
        _posts.SetupRecentPosts(PostFactory.Scored("only", hoursAgo: 12));

        // Act
        await Job().RunAsync(Ct);

        // Assert
        Assert.Empty(Saved());
    }

    [Fact]
    public async Task RunAsync_WhenStoredSummaryHasSamePosts_RewritesItWithScoresSince()
    {
        // Arrange
        SetupStoredSummary("2026-11-23", collected: 1);
        _posts.SetupRecentPosts(PostFactory.Scored("late", score: 9, hoursAgo: 12));

        // Act
        await Job().RunAsync(Ct);

        // Assert
        Assert.Equivalent(new { Day = "2026-11-23", Collected = 1, Scored = 1 }, Assert.Single(Saved()));
    }
}
