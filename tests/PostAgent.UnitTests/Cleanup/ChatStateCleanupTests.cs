using Microsoft.Extensions.Options;
using PostAgent.Cleanup;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Cleanup;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Cleanup;

public sealed class ChatStateCleanupTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task RunAsync_Always_DeletesConversationsAboutDigestsOlderThanRetention(int retentionDays)
    {
        // Which conversation is stale is decided by the store (BlobChatStateStoreTests); this sets the cutoff.
        // Arrange
        var store = new Mock<IChatStateStore>();
        store.Setup(s => s.DeleteOlderThanAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(2);
        var cleanup = new ChatStateCleanup(store.Object, Options.Create(OptionsFactory.Valid(o => o.RetentionDays = retentionDays)));

        // Act
        var deleted = await cleanup.RunAsync(CleanupRequest.For(new DateOnly(2026, 11, 23)), TestClock.Now, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, deleted);
        store.Verify(s => s.DeleteOlderThanAsync(TestClock.Now.AddDays(-retentionDays), It.IsAny<CancellationToken>()), Times.Once);
    }
}
