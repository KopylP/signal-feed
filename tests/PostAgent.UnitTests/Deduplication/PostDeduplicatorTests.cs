using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Deduplication;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Deduplication;

public sealed class PostDeduplicatorTests
{
    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<IEmbeddingGenerator<string, Embedding<float>>> _embeddings = new();
    private readonly Mock<IPostQueue> _scoring = new();
    private readonly Mock<IDeduplicationLock> _lock = new();
    private readonly Mock<IAsyncDisposable> _lockHandle = new();

    public PostDeduplicatorTests()
    {
        _lockHandle.Setup(h => h.DisposeAsync()).Returns(ValueTask.CompletedTask);
        _lock.Setup(l => l.AcquireAsync(It.IsAny<CancellationToken>())).ReturnsAsync(_lockHandle.Object);
        _embeddings.SetupVectors();
        _posts.SetupRecentPosts();
    }

    private PostDeduplicator CreateDeduplicator() =>
        new(_posts.Object, _embeddings.Object, _scoring.Object, _lock.Object,
            EffectiveOptionsFactory.From(OptionsFactory.Default(o => o.ScoringBatchSize = 3)).Object,
            new FakeTimeProvider(TestClock.Now), NullLogger<PostDeduplicator>.Instance);

    // A post stored by an earlier run: its vector points along the first axis.
    private static PostEntity Earlier(string rowKey, string text, double hoursAgo, PostStatus status)
    {
        var post = PostFactory.Unscored(rowKey, hoursAgo, text: text);
        post.Status = status;
        post.Embedding = PostVectors.ToBytes([1, 0, .. new float[510]]);
        return post;
    }

    private void VerifyQueued(params PostEntity[] posts) =>
        _scoring.Verify(q => q.EnqueueAsync(
            It.Is<IReadOnlyList<PostRef>>(refs => refs.SequenceEqual(posts.Select(p => p.ToRef()))), 3, It.IsAny<CancellationToken>()), Times.Once);

    private void VerifyNothingQueued() =>
        _scoring.Verify(q => q.EnqueueAsync(
            It.Is<IReadOnlyList<PostRef>>(refs => refs.Count > 0), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);

    [Fact]
    public async Task DeduplicateAsync_WhenPostsAreNew_SavesTheirVectorsAndQueuesThemForScoring()
    {
        // Arrange
        var a = PostFactory.Unscored("a", text: "Google core update");
        var b = PostFactory.Unscored("b", text: "Bing adds AI answers");
        _posts.SetupStoredPosts(a, b);

        // Act
        await CreateDeduplicator().DeduplicateAsync([a.ToRef(), b.ToRef()], TestContext.Current.CancellationToken);

        // Assert
        _posts.Verify(p => p.SaveEmbeddingsAsync(
            It.Is<IEnumerable<PostEntity>>(saved => saved.SequenceEqual(new[] { a, b })), It.IsAny<CancellationToken>()), Times.Once);
        Assert.All([a, b], p => Assert.Equal(PostVectors.Dimensions * sizeof(float), p.Embedding?.Length));
        VerifyQueued(a, b);
    }

    [Fact]
    public async Task DeduplicateAsync_WhenPostReadsLikeEarlierOne_MarksItDuplicateAndQueuesNothing()
    {
        // Arrange
        var earlier = Earlier("first", "Google rolls out the November core update", hoursAgo: 3, PostStatus.Scored);
        var repeat = PostFactory.Unscored("second", text: "Google started the core update of November");
        _embeddings.SetupVectors(new() { [repeat.Text] = [0.98f, 0.1f] });
        _posts.SetupStoredPosts(repeat);
        _posts.SetupRecentPosts(earlier, repeat);

        // Act
        await CreateDeduplicator().DeduplicateAsync([repeat.ToRef()], TestContext.Current.CancellationToken);

        // Assert
        VerifyNothingQueued();
        Assert.Equivalent(new { DuplicateOf = "first", Status = PostStatus.Scored }, repeat);
        _posts.Verify(p => p.SaveEmbeddingsAsync(
            It.Is<IEnumerable<PostEntity>>(saved => saved.Single() == repeat), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeduplicateAsync_Always_EmbedsOutsideLockAndChecksAndSavesInsideIt()
    {
        // Arrange
        var a = PostFactory.Unscored("a", text: Any.String());
        _posts.SetupStoredPosts(a);
        var order = new CallOrder();
        _embeddings.Setup(e => e.GenerateAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<EmbeddingGenerationOptions?>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("embed"))
            .ReturnsAsync(new GeneratedEmbeddings<Embedding<float>>([new Embedding<float>(new float[PostVectors.Dimensions])]));
        _lock.Setup(l => l.AcquireAsync(It.IsAny<CancellationToken>())).Callback(() => order.Add("lock")).ReturnsAsync(_lockHandle.Object);
        _posts.Setup(p => p.GetSinceAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<PostFields>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("check")).ReturnsAsync([]);
        _posts.Setup(p => p.SaveEmbeddingsAsync(It.IsAny<IEnumerable<PostEntity>>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("save")).Returns(Task.CompletedTask);
        _lockHandle.Setup(h => h.DisposeAsync()).Callback(() => order.Add("release")).Returns(ValueTask.CompletedTask);
        _scoring.Setup(q => q.EnqueueAsync(It.IsAny<IReadOnlyList<PostRef>>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("enqueue")).Returns(Task.CompletedTask);

        // Act
        await CreateDeduplicator().DeduplicateAsync([a.ToRef()], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["embed", "lock", "check", "save", "release", "enqueue"], order.Calls);
    }

    [Fact]
    public async Task DeduplicateAsync_WhenSaveFails_ThrowsReleasesLockAndQueuesNothing()
    {
        // Arrange
        var a = PostFactory.Unscored("a", text: Any.String());
        _posts.SetupStoredPosts(a);
        _posts.Setup(p => p.SaveEmbeddingsAsync(It.IsAny<IEnumerable<PostEntity>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException(Any.String()));

        // Act
        var error = await Record.ExceptionAsync(() => CreateDeduplicator().DeduplicateAsync([a.ToRef()], TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        _lockHandle.Verify(h => h.DisposeAsync(), Times.Once);
        _scoring.Verify(q => q.EnqueueAsync(It.IsAny<IReadOnlyList<PostRef>>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeduplicateAsync_WhenEmbeddingFails_QueuesPostsWithoutVectorsAndTakesNoLock()
    {
        // Arrange
        var a = PostFactory.Unscored("a", text: Any.String());
        _posts.SetupStoredPosts(a);
        _embeddings.SetupFailure(new InvalidOperationException(Any.String()));

        // Act
        await CreateDeduplicator().DeduplicateAsync([a.ToRef()], TestContext.Current.CancellationToken);

        // Assert
        _lock.Verify(l => l.AcquireAsync(It.IsAny<CancellationToken>()), Times.Never);
        _posts.Verify(p => p.SaveEmbeddingsAsync(It.IsAny<IEnumerable<PostEntity>>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyQueued(a);
    }

    [Fact]
    public async Task DeduplicateAsync_WhenRetriedAfterQueueFailure_QueuesRestAgainWithoutEmbedding()
    {
        // Arrange: the first attempt saved the vectors and the duplicate's decision, then the queue send failed
        var earlier = Earlier("first", "Google rolls out the core update", hoursAgo: 3, PostStatus.Scored);
        var repeat = Earlier("second", "Google started the core update", hoursAgo: 1, PostStatus.Scored);
        repeat.DuplicateOf = "first";
        var other = Earlier("third", "Bing adds AI answers", hoursAgo: 1, PostStatus.New);
        other.Embedding = PostVectors.ToBytes([0, 1, .. new float[510]]);
        _posts.SetupStoredPosts(repeat, other);
        _posts.SetupRecentPosts(earlier, repeat, other);

        // Act
        await CreateDeduplicator().DeduplicateAsync([repeat.ToRef(), other.ToRef()], TestContext.Current.CancellationToken);

        // Assert
        _embeddings.VerifyNeverCalled();
        VerifyQueued(other);
    }

    [Fact]
    public async Task DeduplicateAsync_WhenRepostWasHandledFirst_DropsOriginalEvenThoughItWasPublishedEarlier()
    {
        // Arrange
        var repost = Earlier("b", "Repost: Google core update", hoursAgo: 1, PostStatus.New);
        var original = PostFactory.Unscored("a", hoursAgo: 2, text: "Google core update");
        _embeddings.SetupVectors(new() { [original.Text] = [0.99f, 0.05f] });
        _posts.SetupStoredPosts(original);
        _posts.SetupRecentPosts(repost, original);

        // Act
        await CreateDeduplicator().DeduplicateAsync([original.ToRef()], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("b", original.DuplicateOf);
        VerifyNothingQueued();
    }

    [Fact]
    public async Task DeduplicateAsync_WhenPostIsAlreadyScored_DoesNothing()
    {
        // Arrange
        var scored = PostFactory.Scored("a", score: 8);
        _posts.SetupStoredPosts(scored);

        // Act
        await CreateDeduplicator().DeduplicateAsync([scored.ToRef()], TestContext.Current.CancellationToken);

        // Assert
        _embeddings.VerifyNeverCalled();
        _scoring.Verify(q => q.EnqueueAsync(It.IsAny<IReadOnlyList<PostRef>>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
