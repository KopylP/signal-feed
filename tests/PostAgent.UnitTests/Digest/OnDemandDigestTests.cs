using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Digest;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Digest;

public sealed class OnDemandDigestTests
{
    private static readonly DigestRequest LastDay = new(TestChats.Owner, TestClock.Now.AddHours(-24), TestClock.Now);

    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<IDigestSummarizer> _summarizer = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();

    // Any overview the summarizer writes.
    private readonly string _overview = Any.String("Огляд");

    public OnDemandDigestTests() => _summarizer.SetupOverview(_overview);

    [Fact]
    public async Task RunAsync_WhenPeriodHasPosts_SendsDigestOnlyToAskingChatAndMarksNothing()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored(hoursAgo: 2));
        var digest = CreateDigest();

        // Act
        await digest.RunAsync(LastDay, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(_notifier.Broadcasts());
        var (chatId, html) = Assert.Single(_notifier.Replies());
        Assert.Equal(TestChats.Owner, chatId);
        Assert.Contains(_overview, html, StringComparison.Ordinal);
        _posts.VerifyNeverMarkedSent();
    }

    [Fact]
    public async Task RunAsync_Always_QueriesPostsOfRequestedPeriod()
    {
        // Arrange
        _posts.SetupRecentPosts();
        var digest = CreateDigest();

        // Act
        await digest.RunAsync(LastDay, TestContext.Current.CancellationToken);

        // Assert
        _posts.Verify(p => p.GetSinceAsync(LastDay.Since, LastDay.Until, PostFields.WithoutEmbedding, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WhenPostsWereSentOrAreDuplicatesOrUnscored_SummarizesOnlySentAndScoredOnes()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Sent("sent", hoursAgo: 2), PostFactory.Duplicate("dup", of: "sent", score: Any.Int(0, 10), hoursAgo: 2), PostFactory.Unscored("new"));
        var digest = CreateDigest();

        // Act
        await digest.RunAsync(LastDay, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["sent"], Assert.Single(_summarizer.SummarizedItems()).Select(i => i.Post.RowKey));
    }

    [Fact]
    public async Task RunAsync_WhenPostIsOutsidePeriod_LeavesItOut()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored("in", hoursAgo: 2), PostFactory.Scored("out", hoursAgo: 30));
        var digest = CreateDigest();

        // Act
        await digest.RunAsync(LastDay, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["in"], Assert.Single(_summarizer.SummarizedItems()).Select(i => i.Post.RowKey));
    }

    [Fact]
    public async Task RunAsync_WhenPeriodHasNoScoredPosts_SaysSo()
    {
        // Arrange
        _posts.SetupRecentPosts();
        var digest = CreateDigest();

        // Act
        await digest.RunAsync(LastDay, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("оцінених постів не знайшов", Assert.Single(_notifier.Replies()).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WhenSummarizerFails_SendsPostsWithScoringReason()
    {
        // Arrange
        var post = PostFactory.Scored(hoursAgo: 2);
        _posts.SetupRecentPosts(post);
        _summarizer.SetupFailure(new InvalidOperationException(Any.String()));
        var digest = CreateDigest();

        // Act
        await digest.RunAsync(LastDay, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains(post.Reason ?? string.Empty, Assert.Single(_notifier.Replies()).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WhenStorageFails_TellsReaderAndDoesNotThrow()
    {
        // Arrange
        _posts.SetupReadFailure(new InvalidOperationException(Any.String()));
        var digest = CreateDigest();

        // Act
        await digest.RunAsync(LastDay, TestContext.Current.CancellationToken);

        // Assert
        _notifier.Verify(n => n.SendToAsync(TestChats.Owner, DigestTexts.Failed, It.IsAny<CancellationToken>()), Times.Once);
        _notifier.VerifyNoOtherCalls();
    }

    private OnDemandDigest CreateDigest() => new(
        _posts.Object,
        _summarizer.Object,
        _notifier.Object,
        EffectiveOptionsFactory.From(OptionsFactory.Default(o => o.TimeZone = "UTC")).Object,
        NullLogger<OnDemandDigest>.Instance);
}
