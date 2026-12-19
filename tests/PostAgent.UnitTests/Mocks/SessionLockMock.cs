using PostAgent.Shared.TelegramSession;

namespace PostAgent.UnitTests.Mocks;

public static class SessionLockMock
{
    // The lock is free: the run gets this handle; verify its DisposeAsync to see the lock released.
    public static Mock<IAsyncDisposable> SetupFree(this Mock<ISessionLock> sessionLock)
    {
        var handle = new Mock<IAsyncDisposable>();
        handle.Setup(h => h.DisposeAsync()).Returns(ValueTask.CompletedTask);
        sessionLock.Setup(l => l.TryAcquireAsync(It.IsAny<CancellationToken>())).ReturnsAsync(handle.Object);
        return handle;
    }

    // Another collection or a sign-in holds the session.
    public static void SetupBusy(this Mock<ISessionLock> sessionLock) =>
        sessionLock.Setup(l => l.TryAcquireAsync(It.IsAny<CancellationToken>())).ReturnsAsync((IAsyncDisposable?)null);
}
