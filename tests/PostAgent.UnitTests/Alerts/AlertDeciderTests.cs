using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Alerts;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;
using PostAgent.Shared.Topics;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Alerts;

public sealed class AlertDeciderTests
{
    private const string Topic = "google core update";

    // The group in AlertSources; any name.
    private static readonly string Group = Any.String("group");

    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<IFollowedTopicStore> _topics = new();
    private readonly Mock<IAlertDecisionLock> _lock = new();
    private readonly Mock<IAlertQueue> _queue = new();
    private readonly Mock<IAsyncDisposable> _lockHandle;

    public AlertDeciderTests()
    {
        _lockHandle = _lock.SetupHandle();
        _topics.Setup(t => t.LoadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new Dictionary<string, float[]>());
        _posts.SetupRecentPosts();
    }

    private AlertDecider CreateDecider(Action<AgentOptions>? configure = null)
    {
        var options = OptionsFactory.Default(o =>
        {
            o.AlertSources = Group;
            o.AlertTimeZone = "UTC";
            o.Watches = Topic;
            configure?.Invoke(o);
        });
        return new AlertDecider(_posts.Object, _topics.Object, _lock.Object, _queue.Object, EffectiveOptionsFactory.From(options).Object,
            new FakeTimeProvider(TestClock.Now), NullLogger<AlertDecider>.Instance);
    }

    // A channel post whose words match Topic; any score, since a topic alert does not look at it.
    private static PostEntity WatchedPost(string? rowKey = null, double hoursAgo = 1, string text = "Google core update is out") =>
        PostFactory.Scored(rowKey, Any.Int(0, 10), hoursAgo, text: text);

    // An important post of the alerted group.
    private static PostEntity HotPost(string? rowKey = null, double hoursAgo = 1, PostStatus status = PostStatus.Scored, DateTimeOffset? alertedAt = null,
        string? text = null) =>
        PostFactory.FromGroup(rowKey, score: Any.Int(9, 10), hoursAgo, Group, status: status, alertedAt: alertedAt, text: text);

    // A post vector whose first values are these and the rest zero.
    private static byte[] Embedding(params float[] head) => PostVectors.ToBytes([.. head, .. new float[512 - head.Length]]);

    private static float[] TopicVector(params float[] head) => [.. head, .. new float[512 - head.Length]];

    private void VerifyQueued(AlertKind kind, params AlertedPost[] posts) =>
        _queue.Verify(q => q.EnqueueAsync(
            It.Is<AlertRequest>(r => r.Kind == kind && r.Posts.SequenceEqual(posts)), It.IsAny<CancellationToken>()), Times.Once);

    private void VerifyNothingQueued() =>
        _queue.Verify(q => q.EnqueueAsync(It.IsAny<AlertRequest>(), It.IsAny<CancellationToken>()), Times.Never);

    [Fact]
    public async Task DecideAsync_WhenGroupPostIsImportant_MarksItAlertedBeforeQueueingGroupAlert()
    {
        // Arrange
        var hot = HotPost();
        _posts.SetupStoredPosts(hot);
        var order = new CallOrder();
        _posts.Setup(p => p.MarkAlertDecidedAsync(It.IsAny<IEnumerable<PostEntity>>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("mark")).Returns(Task.CompletedTask);
        _queue.Setup(q => q.EnqueueAsync(It.IsAny<AlertRequest>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("enqueue")).Returns(Task.CompletedTask);

        // Act
        await CreateDecider().DecideAsync([hot], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["mark", "enqueue"], order.Calls);
        _posts.Verify(p => p.MarkAlertDecidedAsync(
            It.Is<IEnumerable<PostEntity>>(marked => marked.Single() == hot && hot.AlertedAt == TestClock.Now), It.IsAny<CancellationToken>()), Times.Once);
        VerifyQueued(AlertKind.Group, new AlertedPost(hot.PartitionKey, hot.RowKey));
    }

    [Fact]
    public async Task DecideAsync_WhenPostMatchesFollowedTopicByWords_QueuesTopicAlertWhateverItsScore()
    {
        // Arrange
        var post = WatchedPost();
        _posts.SetupStoredPosts(post);
        Assert.Equivalent(new { WatchAlertedAt = (DateTimeOffset?)null, AlertedAt = (DateTimeOffset?)null }, post);

        // Act
        await CreateDecider().DecideAsync([post], TestContext.Current.CancellationToken);

        // Assert
        VerifyQueued(AlertKind.Topic, new AlertedPost(post.PartitionKey, post.RowKey, Topic));
        Assert.Equivalent(new { WatchAlertedAt = (DateTimeOffset?)TestClock.Now, AlertedAt = (DateTimeOffset?)null }, post);
    }

    [Fact]
    public async Task DecideAsync_WhenTopicVectorIsClose_QueuesTopicAlertWithoutMatchingWords()
    {
        // Arrange
        var post = WatchedPost(text: "Google оновив основний алгоритм ранжування");
        post.Embedding = Embedding(1, 0);
        _posts.SetupStoredPosts(post);
        _topics.Setup(t => t.LoadAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, float[]> { [Topic] = TopicVector(0.9f, 0.3f) });

        // Act
        await CreateDecider().DecideAsync([post], TestContext.Current.CancellationToken);

        // Assert
        VerifyQueued(AlertKind.Topic, new AlertedPost(post.PartitionKey, post.RowKey, Topic));
    }

    [Fact]
    public async Task DecideAsync_WhenTopicVectorIsFar_QueuesNothing()
    {
        // Arrange
        var post = WatchedPost(text: "Bing додав відповіді ШІ");
        post.Embedding = Embedding(1, 0);
        _posts.SetupStoredPosts(post);
        _topics.Setup(t => t.LoadAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, float[]> { [Topic] = TopicVector(0.3f, 0.95f) });

        // Act
        await CreateDecider().DecideAsync([post], TestContext.Current.CancellationToken);

        // Assert
        VerifyNothingQueued();
        _posts.VerifyNeverMarkedAlertDecided();
    }

    [Fact]
    public async Task DecideAsync_WhenTopicVectorsCannotBeRead_StillMatchesByWords()
    {
        // Arrange
        var post = WatchedPost();
        _posts.SetupStoredPosts(post);
        _topics.Setup(t => t.LoadAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException(Any.String()));

        // Act
        await CreateDecider().DecideAsync([post], TestContext.Current.CancellationToken);

        // Assert
        VerifyQueued(AlertKind.Topic, new AlertedPost(post.PartitionKey, post.RowKey, Topic));
    }

    [Fact]
    public async Task DecideAsync_DuringQuietHours_TakesNoLockAndQueuesNothing()
    {
        // Arrange
        var hot = HotPost();
        _posts.SetupStoredPosts(hot);

        // Act
        await CreateDecider(o => o.AlertQuietHours = "07:00-09:00").DecideAsync([hot], TestContext.Current.CancellationToken);

        // Assert
        _lock.Verify(l => l.AcquireAsync(It.IsAny<CancellationToken>()), Times.Never);
        _posts.VerifyNeverMarkedAlertDecided();
        VerifyNothingQueued();
    }

    [Fact]
    public async Task DecideAsync_WhenAnotherDecisionAlreadyMarkedPosts_QueuesNothingAndReleasesLock()
    {
        // Arrange: the batch still holds the posts as they were, but they are read again under the lock
        var hot = HotPost();
        var watched = WatchedPost();
        var storedHot = HotPost(alertedAt: TestClock.Now.AddMinutes(-Any.Int(1, 60)));
        var storedWatched = WatchedPost();
        storedWatched.WatchAlertedAt = TestClock.Now.AddMinutes(-Any.Int(1, 60));
        _posts.SetupStoredPosts(storedHot, storedWatched);

        // Act
        await CreateDecider().DecideAsync([hot, watched], TestContext.Current.CancellationToken);

        // Assert
        VerifyNothingQueued();
        _posts.VerifyNeverMarkedAlertDecided();
        _lockHandle.Verify(h => h.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task DecideAsync_Always_ReadsRecentPostsOfAlertWindowPlusCooldown()
    {
        // Arrange
        var hot = HotPost();
        _posts.SetupStoredPosts(hot);

        var window = Any.Int(1, 24);
        var cooldown = Any.Int(0, 24);
        var decider = CreateDecider(o =>
        {
            o.AlertWindowHours = window;
            o.AlertCooldownHours = cooldown;
        });

        // Act
        await decider.DecideAsync([hot], TestContext.Current.CancellationToken);

        // Assert
        _posts.Verify(p => p.GetSinceAsync(TestClock.Now.AddHours(-(window + cooldown)), TestClock.Now, PostFields.Metadata, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DecideAsync_WhenGroupWasAlertedWithinCooldown_QueuesNothing()
    {
        // Arrange: the earlier post was published before the cooldown (3 hours) began but alerted inside it, so the cooldown holds
        var earlier = HotPost(hoursAgo: 3.5, status: PostStatus.Sent, alertedAt: TestClock.Now.AddHours(-Any.Double(0, 3)));
        var hot = HotPost();
        _posts.SetupStoredPosts(hot);
        _posts.SetupRecentPosts(earlier, hot);

        // Act
        await CreateDecider().DecideAsync([hot], TestContext.Current.CancellationToken);

        // Assert
        VerifyNothingQueued();
    }

    [Fact]
    public async Task DecideAsync_WhenGroupPostAlsoMatchesTopic_QueuesOnlyGroupAlert()
    {
        // Arrange
        var hot = HotPost(text: "Google core update is out");
        _posts.SetupStoredPosts(hot);

        // Act
        await CreateDecider().DecideAsync([hot], TestContext.Current.CancellationToken);

        // Assert
        VerifyQueued(AlertKind.Group, new AlertedPost(hot.PartitionKey, hot.RowKey));
        _queue.Verify(q => q.EnqueueAsync(It.Is<AlertRequest>(r => r.Kind == AlertKind.Topic), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DecideTopicAsync_WhenTopicIsNew_QueuesUnannouncedMatchesOfLastDay()
    {
        // Arrange
        var recent = WatchedPost("recent", hoursAgo: 20);
        var old = WatchedPost("old", hoursAgo: 30);
        var sent = WatchedPost("sent");
        sent.Status = PostStatus.Sent;
        var duplicate = WatchedPost("dup");
        duplicate.DuplicateOf = recent.RowKey;
        _posts.SetupRecentPosts(recent, old, sent, duplicate);

        // Act
        await CreateDecider(o => o.Watches = "").DecideTopicAsync(Topic, new float[512], TestContext.Current.CancellationToken);

        // Assert
        _posts.Verify(p => p.GetSinceAsync(TestClock.Now.AddHours(-26), TestClock.Now, PostFields.All, It.IsAny<CancellationToken>()), Times.Once);
        VerifyQueued(AlertKind.Topic, new AlertedPost(recent.PartitionKey, "recent", Topic));
    }
}
