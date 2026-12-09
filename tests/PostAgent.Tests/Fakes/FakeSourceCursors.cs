using PostAgent.Collecting;

namespace PostAgent.Tests.Fakes;

internal sealed class FakeSourceCursors(Dictionary<string, int>? initial = null) : ISourceCursors
{
    public Dictionary<string, int> Values { get; } = initial ?? [];

    public Task<int> GetLastPostIdAsync(string username, CancellationToken ct) =>
        Task.FromResult(Values.GetValueOrDefault(username));

    public Task SetLastPostIdAsync(string username, int lastPostId, CancellationToken ct)
    {
        Values[username] = lastPostId;
        return Task.CompletedTask;
    }

    public Task DeleteExceptAsync(IReadOnlyCollection<string> keep, CancellationToken ct)
    {
        foreach (var name in Values.Keys.Where(k => !keep.Contains(k)).ToList())
        {
            Values.Remove(name);
        }

        return Task.CompletedTask;
    }
}
