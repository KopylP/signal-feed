using PostAgent.Shared.TelegramSession;

namespace PostAgent.Tests.Fakes;

internal sealed class FakeSessionLock : ISessionLock
{
    public bool Busy { get; set; }
    public int Acquired { get; private set; }
    public int Released { get; private set; }

    public Task<IAsyncDisposable?> TryAcquireAsync(CancellationToken ct)
    {
        if (Busy)
        {
            return Task.FromResult<IAsyncDisposable?>(null);
        }

        Acquired++;
        return Task.FromResult<IAsyncDisposable?>(new Handle(this));
    }

    private sealed class Handle(FakeSessionLock owner) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            owner.Released++;
            return ValueTask.CompletedTask;
        }
    }
}
