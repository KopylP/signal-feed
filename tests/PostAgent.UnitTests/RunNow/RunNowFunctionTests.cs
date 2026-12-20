using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PostAgent.RunNow;
using PostAgent.Shared.Jobs;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.RunNow;

public sealed class RunNowFunctionTests
{
    private readonly Mock<IJob> _digest = Job("digest");
    private readonly Mock<IJob> _collect = Job("collect");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Mock<IJob> Job(string name)
    {
        var job = new Mock<IJob>();
        job.Setup(j => j.Name).Returns(name);
        job.Setup(j => j.RunAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return job;
    }

    private RunNowFunction Function(bool enabled = true) =>
        new([_digest.Object, _collect.Object], Options.Create(OptionsFactory.Valid(o => o.ManualRunsEnabled = enabled)), NullLogger<RunNowFunction>.Instance);

    private void VerifyRuns(Mock<IJob> job, Times times) => job.Verify(j => j.RunAsync(It.IsAny<CancellationToken>()), times);

    [Theory]
    [InlineData("digest")]
    [InlineData("  Digest\n")]
    [InlineData("DIGEST")]
    public async Task Run_WhenMessageNamesJob_RunsOnlyThatJob(string message)
    {
        // Act
        await Function().Run(message, Ct);

        // Assert
        VerifyRuns(_digest, Times.Once());
        VerifyRuns(_collect, Times.Never());
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Run_WhenMessageNamesNoKnownJob_RunsNothing(string message)
    {
        // Act
        await Function().Run(message, Ct);

        // Assert
        VerifyRuns(_digest, Times.Never());
        VerifyRuns(_collect, Times.Never());
    }

    [Fact]
    public async Task Run_WhenManualRunsAreDisabled_RunsNothing()
    {
        // Act
        await Function(enabled: false).Run("digest", Ct);

        // Assert
        VerifyRuns(_digest, Times.Never());
        _digest.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Run_WhenJobFails_DoesNotRethrowSoMessageIsNotRetried()
    {
        // A retry would send the digest or move the cursors again.
        // Arrange
        _collect.Setup(j => j.RunAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException(Any.String()));

        // Act
        var error = await Record.ExceptionAsync(() => Function().Run("collect", Ct));

        // Assert
        Assert.Null(error);
        VerifyRuns(_collect, Times.Once());
    }

    [Fact]
    public async Task Run_WhenJobIsCancelled_DoesNotRethrowSoShutdownDoesNotRerunIt()
    {
        // Arrange
        _collect.Setup(j => j.RunAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());

        // Act
        var error = await Record.ExceptionAsync(() => Function().Run("collect", Ct));

        // Assert
        Assert.Null(error);
    }
}
