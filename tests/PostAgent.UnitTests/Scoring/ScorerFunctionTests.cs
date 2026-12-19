using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Scoring;
using PostAgent.Shared.Alerts;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Scoring;

public sealed class ScorerFunctionTests
{
    [Fact]
    public async Task Run_Always_ScoresReferencesOfQueueMessage()
    {
        // Arrange
        var post = PostFactory.Scored("a");
        var posts = new Mock<IPostRepository>();
        posts.SetupStoredPosts(post);
        var stage = new ScoringStage(posts.Object, Mock.Of<IPostScorer>(), Mock.Of<IAlertDecider>(), NullLogger<ScoringStage>.Instance);

        // Act
        await new ScorerFunction(stage).Run(JsonSerializer.Serialize(new[] { post.ToRef() }), TestContext.Current.CancellationToken);

        // Assert
        posts.Verify(p => p.GetAsync(
            It.Is<IEnumerable<PostRef>>(refs => refs.SequenceEqual(new[] { post.ToRef() })), It.IsAny<CancellationToken>()), Times.Once);
    }
}
