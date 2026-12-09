using PostAgent.Login;

namespace PostAgent.Tests.Fakes;

internal sealed class RecordingLoginQueue : ILoginQueue
{
    public List<LoginRequest> Enqueued { get; } = [];
    public Exception? Failure { get; init; }

    public Task EnqueueAsync(LoginRequest request, CancellationToken ct)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Enqueued.Add(request);
        return Task.CompletedTask;
    }
}
