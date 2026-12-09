using PostAgent.Alerts;

namespace PostAgent.Tests.Fakes;

internal sealed class FakeAlertDecisionLock : IAlertDecisionLock
{
    public int Acquired { get; private set; }
    public int Released { get; private set; }

    public Task<IAsyncDisposable> AcquireAsync(CancellationToken ct)
    {
        Acquired++;
        return Task.FromResult<IAsyncDisposable>(new Handle(this));
    }

    private sealed class Handle(FakeAlertDecisionLock owner) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            owner.Released++;
            return ValueTask.CompletedTask;
        }
    }
}
