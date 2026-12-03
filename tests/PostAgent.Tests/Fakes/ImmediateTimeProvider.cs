namespace PostAgent.Tests.Fakes;

// Fires every timer at once on the thread pool, so a pause taken with Task.Delay(delay, time, ct) costs a test nothing.
internal sealed class ImmediateTimeProvider : TimeProvider
{
    private int _delays;

    public int Delays => _delays;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Interlocked.Increment(ref _delays);
        ThreadPool.QueueUserWorkItem(_ => callback(state));
        return new FiredTimer();
    }

    private sealed class FiredTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => false;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
