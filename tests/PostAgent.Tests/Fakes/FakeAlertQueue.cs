using PostAgent.Alerts;

namespace PostAgent.Tests.Fakes;

internal sealed class FakeAlertQueue : IAlertQueue
{
    public List<AlertRequest> Enqueued { get; } = [];

    public Task EnqueueAsync(AlertRequest request, CancellationToken ct)
    {
        Enqueued.Add(request);
        return Task.CompletedTask;
    }
}
