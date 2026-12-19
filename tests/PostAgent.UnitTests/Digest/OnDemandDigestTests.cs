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

    public OnDemandDigestTests() => _summarizer.SetupOverview("Огляд");

    [Fact]
    public async Task RunAsync_WhenPeriodHasPosts_SendsDigestOnlyToAskingChatAndMarksNothing()
    {
        // Arrange
        _posts.SetupRecentPosts(PostFactory.Scored("a", score: 9, hoursAgo: 2));
        var digest = CreateDigest();

        // Act
        await digest.RunAsync(LastDay, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(_notifier.Broadcasts());
        var (chatId, html) = Assert.Single(_notifier.Replies());
        Assert.Equal(TestChats.Owner, chatId);
        Assert.Contains("Огляд", html, StringComparison.Ordinal);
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
        _posts.SetupRecentPosts(PostFactory.Sent("sent", score: 9, hoursAgo: 2), PostFactory.Duplicate("dup", of: "sent", score: 9, hoursAgo: 2), PostFactory.Unscored("new"));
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
        _posts.SetupRecentPosts(PostFactory.Scored("in", score: 7, hoursAgo: 2), PostFactory.Scored("out", score: 9, hoursAgo: 30));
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
        _posts.SetupRecentPosts(PostFactory.Scored("a", score: 9, hoursAgo: 2));
        _summarizer.SetupFailure(new InvalidOperationException("model is down"));
        var digest = CreateDigest();

        // Act
        await digest.RunAsync(LastDay, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("Причина", Assert.Single(_notifier.Replies()).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WhenStorageFails_TellsReaderAndDoesNotThrow()
    {
        // Arrange
        _posts.SetupReadFailure(new InvalidOperationException("storage is down"));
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
