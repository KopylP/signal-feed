using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Deduplication;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Deduplication;

public sealed class DeduplicationFunctionTests
{
    [Fact]
    public async Task Run_Always_DeduplicatesReferencesOfCollectorMessage()
    {
        // Arrange
        var post = PostFactory.Scored("a");
        var posts = new Mock<IPostRepository>();
        posts.SetupStoredPosts(post);
        var deduplicator = new PostDeduplicator(posts.Object, Mock.Of<IEmbeddingGenerator<string, Embedding<float>>>(), Mock.Of<IPostQueue>(),
            Mock.Of<IDeduplicationLock>(), EffectiveOptionsFactory.From(OptionsFactory.Default()).Object,
            new FakeTimeProvider(TestClock.Now), NullLogger<PostDeduplicator>.Instance);

        // Act
        await new DeduplicationFunction(deduplicator).Run(JsonSerializer.Serialize(new[] { post.ToRef() }), TestContext.Current.CancellationToken);

        // Assert
        posts.Verify(p => p.GetAsync(
            It.Is<IEnumerable<PostRef>>(refs => refs.SequenceEqual(new[] { post.ToRef() })), It.IsAny<CancellationToken>()), Times.Once);
    }
}
