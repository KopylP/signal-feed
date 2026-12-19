using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Shared.Alerts;
using PostAgent.Shared.Topics;
using PostAgent.TestKit;
using PostAgent.TopicFollowing;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.TopicFollowing;

public sealed class FollowTopicFunctionTests
{
    [Fact]
    public async Task Run_WithQueueMessage_FollowsItsPhrase()
    {
        // Arrange
        var topics = new Mock<IFollowedTopicStore>();
        topics.Setup(t => t.LoadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new Dictionary<string, float[]>());
        var embeddings = new Mock<IEmbeddingGenerator<string, Embedding<float>>>();
        embeddings.SetupVectors();
        var alerts = new Mock<IAlertDecider>();
        var follower = new TopicFollower(topics.Object, embeddings.Object, alerts.Object,
            EffectiveOptionsFactory.From(OptionsFactory.Valid(o => o.Watches = "ai search")).Object, NullLogger<TopicFollower>.Instance);

        // Act
        await new FollowTopicFunction(follower).Run(JsonSerializer.Serialize("ai search"), TestContext.Current.CancellationToken);

        // Assert
        alerts.Verify(a => a.DecideTopicAsync("ai search", It.IsAny<float[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
