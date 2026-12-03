namespace PostAgent.Shared.Posts;

public interface IPostRepository
{
    Task AddIfMissingAsync(PostEntity post, CancellationToken ct);

    Task<IReadOnlyList<PostEntity>> GetAsync(IEnumerable<PostRef> refs, CancellationToken ct);

    // Posts published since `since`, filtered by the table; fields says which columns come back.
    Task<IReadOnlyList<PostEntity>> GetSinceAsync(DateTimeOffset since, DateTimeOffset now, PostFields fields, CancellationToken ct);

    // The embedding stage's result: the vector, and for a near-duplicate DuplicateOf and its status.
    Task SaveEmbeddingsAsync(IEnumerable<PostEntity> posts, CancellationToken ct);

    Task SaveScoresAsync(IEnumerable<PostEntity> posts, CancellationToken ct);

    // The marks of a decided alert (AlertedAt, WatchAlertedAt), saved before the alert is queued.
    Task MarkAlertDecidedAsync(IEnumerable<PostEntity> posts, CancellationToken ct);

    Task MarkSentAsync(IEnumerable<PostEntity> posts, DateTimeOffset? alertedAt, CancellationToken ct);

    Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct);
}
