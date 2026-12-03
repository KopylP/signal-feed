using PostAgent.Chat.Answering;

namespace PostAgent.Tests.Fakes;

// Records which chats took the lock and lets a test look at the state at the moment it is taken and released.
internal sealed class FakeChatTurnLock : IChatTurnLock
{
    public List<long> Acquired { get; } = [];
    public int Released { get; private set; }
    public Action? OnAcquire { get; set; }
    public Action? OnRelease { get; set; }

    public Task<IAsyncDisposable> AcquireAsync(long chatId, CancellationToken ct)
    {
        Acquired.Add(chatId);
        OnAcquire?.Invoke();
        return Task.FromResult<IAsyncDisposable>(new Handle(this));
    }

    private sealed class Handle(FakeChatTurnLock owner) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            owner.Released++;
            owner.OnRelease?.Invoke();
            return ValueTask.CompletedTask;
        }
    }
}
