using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Cleanup;
using PostAgent.Shared.Cleanup;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Cleanup;

public sealed class CleanupRunnerTests
{
    private static readonly CleanupRequest Through23 = CleanupRequest.For(new DateOnly(2026, 11, 23));

    private readonly Mock<ICleanupTask> _first = Task("one", removed: 3);
    private readonly Mock<ICleanupTask> _second = Task("two", removed: 0);

    private static Mock<ICleanupTask> Task(string name, int removed)
    {
        var task = new Mock<ICleanupTask>();
        task.Setup(t => t.Name).Returns(name);
        task.Setup(t => t.RunAsync(It.IsAny<CleanupRequest>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(removed);
        return task;
    }

    private CleanupRunner Runner() => new([_first.Object, _second.Object], new FakeTimeProvider(TestClock.Now), NullLogger<CleanupRunner>.Instance);

    [Fact]
    public async Task RunAsync_Always_RunsEveryTaskWithRequestAndCurrentTime()
    {
        // Act
        await Runner().RunAsync(Through23, TestContext.Current.CancellationToken);

        // Assert
        _first.Verify(t => t.RunAsync(Through23, TestClock.Now, It.IsAny<CancellationToken>()), Times.Once);
        _second.Verify(t => t.RunAsync(Through23, TestClock.Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WhenTaskFails_RunsOthersThenFailsSoQueueRetries()
    {
        // The tasks are idempotent: a retry repeats them all.
        // Arrange
        _first.Setup(t => t.RunAsync(It.IsAny<CleanupRequest>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        // Act
        var error = await Record.ExceptionAsync(() => Runner().RunAsync(Through23, TestContext.Current.CancellationToken));

        // Assert
        Assert.Single(Assert.IsType<AggregateException>(error).InnerExceptions);
        _second.Verify(t => t.RunAsync(Through23, TestClock.Now, It.IsAny<CancellationToken>()), Times.Once);
    }
}
