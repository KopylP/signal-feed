using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Collecting;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;
using PostAgent.Shared.TelegramSession;
using PostAgent.TestKit;
using PostAgent.TestKit.Collecting;
using PostAgent.TestKit.Settings;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Collecting;

public sealed class CollectorJobTests
{
    private readonly Mock<ISourceReader> _reader = new();
    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<ISourceCursors> _cursors = new();
    private readonly Mock<IPostQueue> _queue = new();
    private readonly Mock<ISessionLock> _sessionLock = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();
    private readonly Mock<IOverridesStore> _overrides = new();
    private readonly Mock<IAsyncDisposable> _sessionHandle;
    private Mock<IEffectiveOptions> _effective = new();

    public CollectorJobTests()
    {
        _sessionHandle = _sessionLock.SetupFree();
        _overrides.SetupStored(null);
    }

    private CollectorJob CreateJob(string sources)
    {
        var options = OptionsFactory.Default(o =>
        {
            o.Sources = sources;
            o.ScoringBatchSize = 2;
        });
        _effective = EffectiveOptionsFactory.From(options);
        var editor = SettingsEditorFactory.Create(_overrides.Object, options);
        var collector = new SourceCollector(_reader.Object, _posts.Object, _cursors.Object, _queue.Object, editor, NullLogger<SourceCollector>.Instance);
        return new CollectorJob(collector, _sessionLock.Object, _notifier.Object, _effective.Object, editor, _cursors.Object, NullLogger<CollectorJob>.Instance);
    }

    private void SetupChannel(string username, params int[] ids) =>
        _reader.Setup(r => r.ReadAsync(username, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SourceBatch(new SourceInfo(username, SourceType.Channel), ids.Select(i => TgMessageFactory.Text(i)).ToList(), ids.Max()));

    private void SetupReadFailure(string username, Exception failure) =>
        _reader.Setup(r => r.ReadAsync(username, It.IsAny<int>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

    private void SetupCursor(string username, int lastPostId) =>
        _cursors.Setup(c => c.GetLastPostIdAsync(username, It.IsAny<CancellationToken>())).ReturnsAsync(lastPostId);

    private void SetupQueueFailure(Exception failure) =>
        _queue.Setup(q => q.EnqueueAsync(It.IsAny<IReadOnlyList<PostRef>>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

    private void VerifyCursorMoved(string username, int lastPostId) =>
        _cursors.Verify(c => c.SetLastPostIdAsync(username, lastPostId, It.IsAny<CancellationToken>()), Times.Once);

    private void VerifyCursorNeverMoved(string username) =>
        _cursors.Verify(c => c.SetLastPostIdAsync(username, It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);

    private static PostRef Ref(string rowKey) => new("2026-11-24", rowKey);

    [Fact]
    public async Task RunAsync_Always_ReadsEffectiveOptionsOnceForAllSources()
    {
        // Arrange
        SetupChannel("news", 1);
        SetupChannel("tech", 1);
        var job = CreateJob("news,tech");

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _effective.Verify(o => o.GetAsync(It.IsAny<CancellationToken>()), Times.Once);
        _reader.Verify(r => r.ReadAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task RunAsync_WhenSessionIsBusy_ReadsNothingAndReportsNothing()
    {
        // Arrange
        _sessionLock.SetupBusy();
        SetupChannel("news", 1);

        // Act
        await CreateJob("news").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _reader.Verify(r => r.ReadAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyCursorNeverMoved("news");
        Assert.Empty(_notifier.Broadcasts());
    }

    [Fact]
    public async Task RunAsync_Always_ReleasesSessionLock()
    {
        // Arrange
        SetupChannel("news", 1);

        // Act
        await CreateJob("news").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _sessionLock.Verify(l => l.TryAcquireAsync(It.IsAny<CancellationToken>()), Times.Once);
        _sessionHandle.Verify(h => h.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WhenSourceHasNewMessages_StoresPostsQueuesThemAndAdvancesCursor()
    {
        // Arrange
        SetupChannel("news", 1, 2, 3);

        // Act
        await CreateJob("news").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _posts.Verify(p => p.AddIfMissingAsync(It.IsAny<PostEntity>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
        _queue.Verify(q => q.EnqueueAsync(
            It.Is<IReadOnlyList<PostRef>>(refs => refs.SequenceEqual(new[] { Ref("news_1"), Ref("news_2"), Ref("news_3") })), 2,
            It.IsAny<CancellationToken>()), Times.Once);
        VerifyCursorMoved("news", 3);
        Assert.Empty(_notifier.Broadcasts());
    }

    [Fact]
    public async Task RunAsync_Always_ReadsFromSavedCursor()
    {
        // Arrange
        var cursor = Any.Int(1, 100_000);
        SetupCursor("news", cursor);
        SetupChannel("news", cursor + 1);

        // Act
        await CreateJob("news").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _reader.Verify(r => r.ReadAsync("news", cursor, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WhenSourceFails_CollectsOthersAndReportsIt()
    {
        // Arrange
        var error = Any.String("error");
        SetupReadFailure("bad", new InvalidOperationException(error));
        SetupChannel("good", 1);

        // Act
        await CreateJob("bad,good").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        VerifyCursorMoved("good", 1);
        VerifyCursorNeverMoved("bad");
        Assert.Contains($"@bad: {error}", Assert.Single(_notifier.Broadcasts()));
    }

    [Fact]
    public async Task RunAsync_WhenSourceIsThrottled_SkipsItQuietly()
    {
        // Arrange
        SetupReadFailure("slow", new SourceThrottledException("FLOOD_WAIT_300", new InvalidOperationException()));

        // Act
        await CreateJob("slow").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        VerifyCursorNeverMoved("slow");
        Assert.Empty(_notifier.Broadcasts());
    }

    [Fact]
    public async Task RunAsync_WhenSeveralSourcesHavePosts_QueuesAllInOneWriteThenAdvancesEachCursor()
    {
        // Arrange
        SetupChannel("news", 1);
        SetupChannel("tech", 5, 6);

        // Act
        await CreateJob("news,tech").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _queue.Verify(q => q.EnqueueAsync(
            It.Is<IReadOnlyList<PostRef>>(refs => refs.SequenceEqual(new[] { Ref("news_1"), Ref("tech_5"), Ref("tech_6") })), 2,
            It.IsAny<CancellationToken>()), Times.Once);
        VerifyCursorMoved("news", 1);
        VerifyCursorMoved("tech", 6);
    }

    [Fact]
    public async Task RunAsync_WhenQueueingFails_KeepsEveryCursorAndReportsEachSource()
    {
        // Arrange
        SetupChannel("news", 1);
        SetupChannel("tech", 5);
        var error = Any.String("error");
        SetupQueueFailure(new InvalidOperationException(error));

        // Act
        await CreateJob("news,tech").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        VerifyCursorNeverMoved("news");
        VerifyCursorNeverMoved("tech");
        var report = Assert.Single(_notifier.Broadcasts());
        Assert.Contains($"@news: {error}", report);
        Assert.Contains($"@tech: {error}", report);
    }

    [Fact]
    public async Task RunAsync_WhenUnverifiedSourceIsReadWithoutPosts_MarksItVerified()
    {
        // Arrange
        _overrides.SetupStored(SettingsOverrides.Empty with { Sources = [new SourceEntry("fresh", false)] });
        _reader.Setup(r => r.ReadAsync("fresh", It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SourceBatch(new SourceInfo("fresh", SourceType.Channel), [], 5));

        // Act
        await CreateJob("fresh").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var saved = Assert.Single(_overrides.Saved());
        Assert.Equal([new SourceEntry("fresh", true)], saved.Sources);
    }

    [Fact]
    public async Task RunAsync_WhenUnverifiedSourceFails_LeavesItUnverified()
    {
        // Arrange
        _overrides.SetupStored(SettingsOverrides.Empty with { Sources = [new SourceEntry("fresh", false)] });
        SetupReadFailure("fresh", new InvalidOperationException(Any.String()));

        // Act
        await CreateJob("fresh").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(_overrides.Saved());
    }

    [Fact]
    public async Task RunAsync_WhenVerifiedMarkCannotBeSaved_StillAdvancesCursorAndReportsNothing()
    {
        // Arrange
        _overrides.SetupStored(SettingsOverrides.Empty with { Sources = [new SourceEntry("fresh", false)] });
        _overrides.SetupSaveFailure(new InvalidOperationException(Any.String()));
        SetupChannel("fresh", 1);

        // Act
        await CreateJob("fresh").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        VerifyCursorMoved("fresh", 1);
        Assert.Empty(_notifier.Broadcasts());
    }

    [Fact]
    public async Task RunAsync_Always_ForgetsCursorsOfSourcesNoLongerListed()
    {
        // Arrange
        SetupChannel("news", 2);

        // Act
        await CreateJob("news").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _cursors.Verify(c => c.DeleteExceptAsync(
            It.Is<IReadOnlyCollection<string>>(keep => keep.SequenceEqual(new[] { "news" })), It.IsAny<CancellationToken>()), Times.Once);
        VerifyCursorMoved("news", 2);
    }

    [Fact]
    public async Task RunAsync_WhenSourcesFail_OffersRemovalOnlyForUnverifiedOnes()
    {
        // Arrange
        _overrides.SetupStored(SettingsOverrides.Empty with { Sources = [new SourceEntry("old", true), new SourceEntry("fresh", false)] });
        SetupReadFailure("old", new InvalidOperationException(Any.String()));
        SetupReadFailure("fresh", new InvalidOperationException(Any.String()));

        // Act
        await CreateJob("old,fresh").RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var keyboard = Assert.Single(_notifier.Keyboards());
        Assert.Equal(["sd:fresh"], keyboard.ButtonData());
    }
}
