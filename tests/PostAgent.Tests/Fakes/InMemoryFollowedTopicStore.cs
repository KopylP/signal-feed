using PostAgent.Shared.Topics;

namespace PostAgent.Tests.Fakes;

internal sealed class InMemoryFollowedTopicStore : IFollowedTopicStore
{
    public Dictionary<string, float[]> Topics { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Exception? ReadFailure { get; set; }
    public int Saves { get; private set; }

    public Task<IReadOnlyDictionary<string, float[]>> LoadAsync(CancellationToken ct) =>
        ReadFailure is not null ? throw ReadFailure : Task.FromResult<IReadOnlyDictionary<string, float[]>>(new Dictionary<string, float[]>(Topics, StringComparer.OrdinalIgnoreCase));

    public Task SaveAsync(string phrase, float[] vector, CancellationToken ct)
    {
        Saves++;
        Topics[phrase] = vector;
        return Task.CompletedTask;
    }
}
