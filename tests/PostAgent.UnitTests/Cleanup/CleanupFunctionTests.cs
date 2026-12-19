using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Cleanup;
using PostAgent.Shared.Cleanup;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Cleanup;

public sealed class CleanupFunctionTests
{
    private readonly Mock<ICleanupTask> _task = new();

    public CleanupFunctionTests()
    {
        _task.Setup(t => t.Name).Returns("one");
        _task.Setup(t => t.RunAsync(It.IsAny<CleanupRequest>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    private CleanupFunction Function() =>
        new(new CleanupRunner([_task.Object], new FakeTimeProvider(TestClock.Now), NullLogger<CleanupRunner>.Instance), NullLogger<CleanupFunction>.Instance);

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"summarizedThrough\":\"yesterday\"}")]
    public async Task Run_WhenRequestIsMalformed_DropsItWithoutCleanupOrFailure(string message)
    {
        // A retry of a message that cannot be read only ends in the poison queue.
        // Act
        var error = await Record.ExceptionAsync(() => Function().Run(message, TestContext.Current.CancellationToken));

        // Assert
        Assert.Null(error);
        _task.Verify(t => t.RunAsync(It.IsAny<CleanupRequest>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Run_WhenRequestIsValid_RunsCleanupWithItsDay()
    {
        // Arrange
        var request = CleanupRequest.For(new DateOnly(2026, 11, 23));

        // Act
        await Function().Run(request.ToMessage(), TestContext.Current.CancellationToken);

        // Assert
        _task.Verify(t => t.RunAsync(request, TestClock.Now, It.IsAny<CancellationToken>()), Times.Once);
    }
}
