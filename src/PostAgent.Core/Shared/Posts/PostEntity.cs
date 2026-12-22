namespace PostAgent.Shared.Posts;

// A collected post and what the stages decided about it. PostRow maps it to its row in the Posts table.
public sealed class PostEntity
{
    private const string PartitionFormat = "yyyy-MM-dd";

    public string PartitionKey { get; set; } = string.Empty;
    public string RowKey { get; set; } = string.Empty;

    // The version of the row the post was read from; empty for a post that was not read from the table.
    public string ETag { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;
    public SourceType SourceType { get; set; }
    public int PostId { get; set; }
    public string? Author { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTimeOffset PublishedAt { get; set; }
    public PostStatus Status { get; set; } = PostStatus.New;

    public int MessageCount { get; set; } = 1;

    public int? Score { get; set; }
    public string? Topic { get; set; }
    public string? Reason { get; set; }
    public string? DuplicateOf { get; set; }
    // When an alert was decided for the post (ADR-0024): AlertedAt for a group alert, which also starts the group's cooldown,
    // WatchAlertedAt for a followed topic. Either one keeps the post from being decided again.
    public DateTimeOffset? AlertedAt { get; set; }
    public DateTimeOffset? WatchAlertedAt { get; set; }

    // PostVectors: written by the embedding stage, empty when the embedding call failed or the post is older than that stage.
    public byte[]? Embedding { get; set; }

    public static string PartitionFor(DateTimeOffset publishedAt) =>
        publishedAt.UtcDateTime.ToString(PartitionFormat);

    public PostRef ToRef() => new(PartitionKey, RowKey);

    public void ApplyScore(PostScore score, IReadOnlySet<string> batchIds)
    {
        Score = Math.Clamp(score.Score, 0, 10);
        Topic = score.Topic;
        Reason = score.Reason;
        DuplicateOf = score.DuplicateOf is { } id && id != RowKey && batchIds.Contains(id) ? id : null;
        Status = PostStatus.Scored;
    }
}
