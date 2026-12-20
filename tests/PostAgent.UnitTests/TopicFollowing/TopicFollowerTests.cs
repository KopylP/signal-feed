using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Shared.Alerts;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Topics;
using PostAgent.TestKit;
using PostAgent.TopicFollowing;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.TopicFollowing;

public sealed class TopicFollowerTests
{
    private static readonly string Topic = Any.String("topic ");
    private static readonly float Vector = Any.Of<float>();

    private readonly Mock<IFollowedTopicStore> _topics = new();
    private readonly Mock<IEmbeddingGenerator<string, Embedding<float>>> _embeddings = new();
    private readonly Mock<IAlertDecider> _alerts = new();

    public TopicFollowerTests()
    {
        SetupStored(new Dictionary<string, float[]> { ["ai search"] = [1] });
        _embeddings.SetupVectors(new Dictionary<string, float[]> { [Topic] = [Vector] });
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void SetupStored(Dictionary<string, float[]> vectors) =>
        _topics.Setup(t => t.LoadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new Dictionary<string, float[]>(vectors, StringComparer.OrdinalIgnoreCase));

    private TopicFollower Follower(string? watches = null) =>
        new(_topics.Object, _embeddings.Object, _alerts.Object, EffectiveOptionsFactory.From(OptionsFactory.Valid(o => o.Watches = watches ?? Topic + ";ai search")).Object,
            NullLogger<TopicFollower>.Instance);

    [Fact]
    public async Task FollowAsync_WhenTopicIsNew_EmbedsItOnceSavesVectorAndHasMatchesDecided()
    {
        // Act
        await Follower().FollowAsync(Topic, Ct);

        // Assert
        _embeddings.Verify(e => e.GenerateAsync(It.Is<IEnumerable<string>>(t => t.SequenceEqual(new[] { Topic })), It.IsAny<EmbeddingGenerationOptions?>(), It.IsAny<CancellationToken>()), Times.Once);
        _topics.Verify(t => t.SaveAsync(Topic, It.Is<float[]>(v => v.Length == PostVectors.Dimensions && v[0] == Vector), It.IsAny<CancellationToken>()), Times.Once);
        _alerts.Verify(a => a.DecideTopicAsync(Topic, It.Is<float[]>(v => v[0] == Vector), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FollowAsync_WhenVectorIsStored_UsesItWithoutEmbedding()
    {
        // Arrange
        float[] stored = [Any.Of<float>()];
        SetupStored(new Dictionary<string, float[]> { [Topic] = stored });

        // Act
        await Follower().FollowAsync(Topic, Ct);

        // Assert
        _embeddings.VerifyNeverCalled();
        _topics.Verify(t => t.SaveAsync(It.IsAny<string>(), It.IsAny<float[]>(), It.IsAny<CancellationToken>()), Times.Never);
        _alerts.Verify(a => a.DecideTopicAsync(Topic, stored, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FollowAsync_WhenTopicWasRemovedBeforeEmbedding_DoesNothing()
    {
        // Act
        await Follower(watches: "ai search").FollowAsync(Topic, Ct);

        // Assert
        _embeddings.VerifyNeverCalled();
        _alerts.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FollowAsync_WhenCachedSettingsLackNewTopic_FollowsItFromFreshSettings()
    {
        // The topic was added on another instance a moment ago; the cached snapshot may not have it yet.
        // Arrange
        var effective = EffectiveOptionsFactory.From(OptionsFactory.Valid(o => o.Watches = "ai search"));
        effective.Setup(o => o.GetFreshAsync(It.IsAny<CancellationToken>())).ReturnsAsync(OptionsFactory.Valid(o => o.Watches = Topic));
        var follower = new TopicFollower(_topics.Object, _embeddings.Object, _alerts.Object, effective.Object, NullLogger<TopicFollower>.Instance);

        // Act
        await follower.FollowAsync(Topic, Ct);

        // Assert
        _alerts.Verify(a => a.DecideTopicAsync(Topic, It.IsAny<float[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FollowAsync_WhenEmbeddingFails_ThrowsSoQueueRetriesAndSavesNothing()
    {
        // Arrange
        _embeddings.SetupFailure(new InvalidOperationException(Any.String()));

        // Act
        var error = await Record.ExceptionAsync(() => Follower().FollowAsync(Topic, Ct));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        _topics.Verify(t => t.SaveAsync(It.IsAny<string>(), It.IsAny<float[]>(), It.IsAny<CancellationToken>()), Times.Never);
        _alerts.VerifyNoOtherCalls();
    }
}
