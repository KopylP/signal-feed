using PostAgent.Shared.Posts;

namespace PostAgent.Tests.Fakes;

internal sealed class FakePostQueue : IPostQueue
{
    public List<PostRef> Enqueued { get; } = [];
    public int Writes { get; private set; }
    public int? BatchSize { get; private set; }
    public Exception? Failure { get; set; }

    public Task EnqueueAsync(IReadOnlyList<PostRef> refs, int batchSize, CancellationToken ct)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Enqueued.AddRange(refs);
        Writes++;
        BatchSize = batchSize;
        return Task.CompletedTask;
    }
}
