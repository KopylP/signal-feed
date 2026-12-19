using PostAgent.Alerts;

namespace PostAgent.UnitTests.Mocks;

public static class AlertDecisionLockMock
{
    // The handle a decision gets; verify its DisposeAsync to see the lock released.
    public static Mock<IAsyncDisposable> SetupHandle(this Mock<IAlertDecisionLock> decisionLock)
    {
        var handle = new Mock<IAsyncDisposable>();
        handle.Setup(h => h.DisposeAsync()).Returns(ValueTask.CompletedTask);
        decisionLock.Setup(l => l.AcquireAsync(It.IsAny<CancellationToken>())).ReturnsAsync(handle.Object);
        return handle;
    }
}
