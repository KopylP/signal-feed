using PostAgent.Cleanup;
using PostAgent.Shared.Cleanup;
using PostAgent.Shared.Stats;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Cleanup;

public sealed class OldDailySummariesCleanupTests
{
    [Fact]
    public async Task RunAsync_Always_DeletesSummariesOlderThanStatsRetention()
    {
        // Arrange
        var store = new Mock<IDailyStatsStore>();
        store.Setup(s => s.DeleteOlderThanAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var options = EffectiveOptionsFactory.From(OptionsFactory.Valid(o => o.StatsRetentionDays = 30));
        var cleanup = new OldDailySummariesCleanup(store.Object, options.Object);

        // Act
        var deleted = await cleanup.RunAsync(CleanupRequest.For(new DateOnly(2026, 11, 23)), TestClock.Now, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, deleted);
        store.Verify(s => s.DeleteOlderThanAsync(new DateOnly(2026, 10, 25), It.IsAny<CancellationToken>()), Times.Once);
    }
}
