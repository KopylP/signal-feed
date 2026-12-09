using PostAgent.Login;

namespace PostAgent.Tests.Fakes;

internal sealed class RecordingSessionStore : ISessionStore
{
    public List<byte[]> Saved { get; } = [];

    public Task SaveAsync(byte[] session, CancellationToken ct)
    {
        Saved.Add(session);
        return Task.CompletedTask;
    }
}
