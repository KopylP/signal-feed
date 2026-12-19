using Microsoft.Extensions.Options;
using PostAgent.Cleanup;
using PostAgent.Shared.Cleanup;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Cleanup;

public sealed class PostsCleanupTests
{
    private readonly Mock<IPostRepository> _posts = new();

    public PostsCleanupTests() =>
        _posts.Setup(p => p.DeleteOlderThanAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(7);

    private PostsCleanup Cleanup(int retentionDays) => new(_posts.Object, Options.Create(OptionsFactory.Valid(o => o.RetentionDays = retentionDays)));

    [Fact]
    public async Task RunAsync_WhenDaysAreSummarized_DeletesDaysOlderThanRetention()
    {
        // Act
        var removed = await Cleanup(retentionDays: 2).RunAsync(CleanupRequest.For(new DateOnly(2026, 11, 23)), TestClock.Now, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(7, removed);
        _posts.Verify(p => p.DeleteOlderThanAsync(TestClock.Now.AddDays(-2), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WhenRetentionReachesUnsummarizedDay_KeepsThatDay()
    {
        // The summaries reach only the 20th: the 21st stays even though the retention would allow deleting it.
        // Act
        await Cleanup(retentionDays: 1).RunAsync(CleanupRequest.For(new DateOnly(2026, 11, 20)), TestClock.Now, TestContext.Current.CancellationToken);

        // Assert
        _posts.Verify(p => p.DeleteOlderThanAsync(new DateTimeOffset(2026, 11, 21, 0, 0, 0, TimeSpan.Zero), It.IsAny<CancellationToken>()), Times.Once);
    }
}
