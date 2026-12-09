using PostAgent.Collecting;

namespace PostAgent.Tests.Fakes;

// A source reader: a result or an error is set for every username.
internal sealed class FakeSourceReader(Dictionary<string, Func<int, SourceBatch>> sources) : ISourceReader
{
    public List<(string Username, int LastPostId)> Reads { get; } = [];

    public Task<SourceBatch> ReadAsync(string username, int lastPostId, CancellationToken ct)
    {
        Reads.Add((username, lastPostId));
        return Task.FromResult(sources[username](lastPostId));
    }

    public void Dispose()
    {
    }
}
