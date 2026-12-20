using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Digest;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Queues;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Digest;

public sealed class DigestJobTests
{
    private static readonly long OtherChat = TestChats.Other();

    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<IDigestSummarizer> _summarizer = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();
    private readonly Mock<IChatStateStore> _chatState = new();
    private readonly Mock<IPoisonQueues> _poisonQueues = new();
    private readonly CallOrder _order = new();

    // Any overview the summarizer writes.
    private readonly string _overview = Any.String("Огляд");

    public DigestJobTests() => _summarizer.SetupOverview(_overview);

    [Fact]
    public async Task RunAsync_Always_ReadsEffectiveOptionsOnceAndUsesTheirDigestSize()
    {
        // Arrange
        var score = Any.Int(1, 10);
        var best = PostFactory.Scored(score: score, hoursAgo: 2);
        _posts.SetupRecentPosts(best, PostFactory.Scored(score: Any.Int(0, score - 1), hoursAgo: 2));
        var options = EffectiveOptionsFactory.From(OptionsFactory.Default(o => o.DigestSize = 1));
        var job = CreateJob(options.Object);

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        options.Verify(o => o.GetAsync(It.IsAny<CancellationToken>()), Times.Once);
        _posts.VerifyMarkedSent(best);
    }

    [Fact]
    public async Task RunAsync_Always_ReadsPostsFromDigestLookbackStart()
    {
        // Arrange
        _posts.SetupRecentPosts();
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _posts.Verify(p => p.GetSinceAsync(
            DigestSelector.QueryStart(TestClock.Now), TestClock.Now, PostFields.WithoutEmbedding, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WhenThereAreNoPosts_SendsNoPostsMessageAndMarksNothing()
    {
        // Arrange
        _posts.SetupRecentPosts();
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([DigestMessage.NoPosts], _notifier.Broadcasts());
        _posts.VerifyNeverMarkedSent();
    }

    [Fact]
    public async Task RunAsync_WhenThereAreNoPosts_NeverTouchesConversation()
    {
        // Arrange
        _posts.SetupRecentPosts();
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _chatState.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RunAsync_WhenPostsAreSelected_SendsOverviewWithEntriesAndMarksPostsSentOnce()
    {
        // Arrange
        var score = Any.Int(1, 10);
        var first = PostFactory.Scored(score: score, hoursAgo: 2);
        var second = PostFactory.Scored(score: Any.Int(0, score - 1), hoursAgo: 3);
        _posts.SetupRecentPosts(first, second);
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var digest = Assert.Single(_notifier.Broadcasts());
        Assert.Contains(_overview, digest, StringComparison.Ordinal);
        Assert.Contains("Пояснення", digest, StringComparison.Ordinal);
        _posts.VerifyMarkedSent(first, second);
    }

    [Fact]
    public async Task RunAsync_WhenDigestIsSent_SendsNoRatingKeyboardAfterIt()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored(hoursAgo: 2));
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _notifier.Verify(n => n.SendAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.SendAsync(It.IsAny<string>(), It.IsAny<InlineKeyboard>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunAsync_WhenPostsWereLeftOut_TellsHowManyCanBeSkipped()
    {
        // Arrange
        var original = PostFactory.Scored(hoursAgo: 2);
        _posts.SetupRecentPosts(original, PostFactory.Duplicate(null, of: original.RowKey, score: Any.Int(0, 10), hoursAgo: 3));
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var digest = Assert.Single(_notifier.Broadcasts());
        Assert.Contains("Можна пропустити", digest, StringComparison.Ordinal);
        Assert.Contains("повторів — 1", digest, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WhenSummarizerFails_SendsPlainDigestWithScoringReasonAndMarksPostsSent()
    {
        // Arrange
        var post = PostFactory.Scored(hoursAgo: 2);
        _posts.SetupRecentPosts(post);
        _summarizer.SetupFailure(new InvalidOperationException(Any.String()));
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains(post.Reason ?? string.Empty, Assert.Single(_notifier.Broadcasts()), StringComparison.Ordinal);
        _posts.VerifyMarkedSent(post);
    }

    [Fact]
    public async Task RunAsync_WhenDigestIsLong_SendsSeveralMessagesThenMarksPostsOnce()
    {
        // Arrange
        _posts.SetupRecentPosts(SevenTopPosts());
        _summarizer.SetupOverview("Огляд", text: new string('с', 700));
        _notifier.RecordBroadcastsIn(_order);
        _posts.RecordMarksIn(_order);
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var sends = _order.Calls.Count(c => c == "send");
        Assert.True(sends > 1, $"Expected several messages, got {sends}");
        Assert.Equal([.. Enumerable.Repeat("send", sends), "mark"], _order.Calls);
    }

    [Fact]
    public async Task RunAsync_WhenLaterMessageFails_ThrowsAndNeverMarksPostsSent()
    {
        // Arrange
        _posts.SetupRecentPosts(SevenTopPosts());
        _summarizer.SetupOverview("Огляд", text: new string('с', 700));
        _notifier.SetupBroadcastFailure(new InvalidOperationException(Any.String()), onCall: 2);
        var job = CreateJob();

        // Act
        var run = () => job.RunAsync(TestContext.Current.CancellationToken);

        // Assert: the next run repeats the digest, a duplicate is better than a lost one.
        await Assert.ThrowsAsync<InvalidOperationException>(run);
        _posts.VerifyNeverMarkedSent();
    }

    [Fact]
    public async Task RunAsync_WhenOnlyUnscoredPostsExist_SendsUnscoredWarningInsteadOfNoPosts()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Unscored(hoursAgo: 3));
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([DigestMessage.Unscored(1)], _notifier.Broadcasts());
        _posts.VerifyNeverMarkedSent();
    }

    [Fact]
    public async Task RunAsync_WhenSomePostsAreUnscored_WarnsAfterDigest()
    {
        // Arrange
        var post = PostFactory.Scored(hoursAgo: 2);
        _posts.SetupRecentPosts(post, PostFactory.Unscored(hoursAgo: 3));
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var messages = _notifier.Broadcasts();
        Assert.Equal(2, messages.Count);
        Assert.Contains(_overview, messages[0], StringComparison.Ordinal);
        Assert.Equal(DigestMessage.Unscored(1), messages[1]);
        _posts.VerifyMarkedSent(post);
    }

    [Fact]
    public async Task RunAsync_WhenDigestIsSent_StartsConversationWithSnapshotAfterMarkingPosts()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored(hoursAgo: 2));
        _posts.RecordMarksIn(_order);
        _chatState.RecordStartsIn(_order);
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _chatState.Verify(s => s.StartNewAsync(
            TestChats.Owner,
            It.Is<ReportSnapshot>(r => r.Overview == _overview && r.ReportId == "20261124080000" && r.Entries.Single().Section == "Headlines"),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(["mark", "start conversation"], _order.Calls);
    }

    [Fact]
    public async Task RunAsync_WhenSeveralChatsAreBound_StartsSameConversationInEach()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored(hoursAgo: 2));
        var job = CreateJob(chats: ChatResolverFactory.For(TestChats.Owner, OtherChat));

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var started = _chatState.StartedConversations();
        Assert.Equal([TestChats.Owner, OtherChat], started.Select(s => s.ChatId));
        Assert.Single(started.Select(s => s.Report.ReportId).Distinct());
    }

    [Fact]
    public async Task RunAsync_WhenSnapshotCannotBeSaved_StillSendsDigestAndMarksPosts()
    {
        // Arrange
        var post = PostFactory.Scored(hoursAgo: 2);
        _posts.SetupRecentPosts(post);
        _chatState.SetupStartFailure(new InvalidOperationException(Any.String()));
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(_notifier.Broadcasts());
        _posts.VerifyMarkedSent(post);
    }

    [Fact]
    public async Task RunAsync_WhenSummarizerFails_StillStartsConversationWithPlainSnapshot()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored(hoursAgo: 2));
        _summarizer.SetupFailure(new InvalidOperationException(Any.String()));
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var (chatId, report) = Assert.Single(_chatState.StartedConversations());
        Assert.Equal(TestChats.Owner, chatId);
        Assert.Single(report.Entries);
    }

    [Fact]
    public async Task RunAsync_WhenPoisonQueuesHoldMessages_WarnsAfterDigest()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored(hoursAgo: 2));
        var toScore = Any.Int(1, 100);
        var toAlert = Any.Int(1, 100);
        _poisonQueues.SetupCounts(new PoisonQueueCount("to-score", toScore), new PoisonQueueCount("to-alert", toAlert));
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        var messages = _notifier.Broadcasts();
        Assert.Equal(2, messages.Count);
        Assert.Contains($"to-score-poison: {toScore}", messages[1], StringComparison.Ordinal);
        Assert.Contains($"to-alert-poison: {toAlert}", messages[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WhenNoPostsAndPoisonQueuesHoldMessages_SendsBothNotices()
    {
        // Arrange
        _posts.SetupRecentPosts();
        var poisoned = new PoisonQueueCount("chat-messages", Any.Int(1, 100));
        _poisonQueues.SetupCounts(poisoned);
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([DigestMessage.NoPosts, DigestMessage.PoisonQueues([poisoned])], _notifier.Broadcasts());
    }

    [Fact]
    public async Task RunAsync_WhenPoisonQueueCheckFails_StillSendsDigestAndMarksPosts()
    {
        // Arrange
        var post = PostFactory.Scored(hoursAgo: 2);
        _posts.SetupRecentPosts(post);
        _poisonQueues.SetupFailure(new InvalidOperationException(Any.String()));
        var job = CreateJob();

        // Act
        await job.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(_notifier.Broadcasts());
        _posts.VerifyMarkedSent(post);
    }

    private static PostEntity[] SevenTopPosts() =>
        [.. Enumerable.Range(0, 7).Select(i => PostFactory.Scored(hoursAgo: 2 + i))];

    private DigestJob CreateJob(IEffectiveOptions? options = null, ChatResolver? chats = null) => new(
        _posts.Object,
        _summarizer.Object,
        _notifier.Object,
        _chatState.Object,
        chats ?? ChatResolverFactory.For(TestChats.Owner),
        options ?? EffectiveOptionsFactory.From(OptionsFactory.Default()).Object,
        _poisonQueues.Object,
        new FakeTimeProvider(TestClock.Now),
        NullLogger<DigestJob>.Instance);
}
