using PostAgent.Shared.Posts;

namespace PostAgent.TestKit;

// Posts as the pipeline leaves them; the defaults (topic "Тема", reason "Причина", 100 chars of text) are what most tests need.
public static class PostFactory
{
    public static PostEntity Scored(string rowKey = "src_1", int score = 5, double hoursAgo = 1, string source = "src",
        string? duplicateOf = null, string? text = null, string? url = null) =>
        Create(rowKey, hoursAgo, source, PostStatus.Scored, score, duplicateOf, text, url);

    public static PostEntity Unscored(string rowKey = "src_1", double hoursAgo = 1, string source = "src", string? text = null) =>
        Create(rowKey, hoursAgo, source, PostStatus.New, score: null, text: text);

    // A near-duplicate the deduplication stage passed on: Scored with no score of its own (ADR-0023).
    public static PostEntity Duplicate(string rowKey, string of, int? score = null, double hoursAgo = 1) =>
        Create(rowKey, hoursAgo, "src", PostStatus.Scored, score, duplicateOf: of);

    public static PostEntity Sent(string rowKey = "src_1", int score = 5, double hoursAgo = 1) =>
        Create(rowKey, hoursAgo, "src", PostStatus.Sent, score);

    // A bundle of group messages (SourceType.Group): what group alerts are chosen from.
    public static PostEntity FromGroup(string rowKey = "chat_1", int score = 9, double hoursAgo = 1, string source = "chat",
        int messages = 1, PostStatus status = PostStatus.Scored, DateTimeOffset? alertedAt = null, string? text = null)
    {
        var post = Create(rowKey, hoursAgo, source, status, score, text: text);
        post.SourceType = SourceType.Group;
        post.MessageCount = messages;
        post.AlertedAt = alertedAt;
        return post;
    }

    private static PostEntity Create(string rowKey, double hoursAgo, string source, PostStatus status, int? score,
        string? duplicateOf = null, string? text = null, string? url = null)
    {
        var published = TestClock.Now.AddHours(-hoursAgo);
        return new PostEntity
        {
            PartitionKey = PostEntity.PartitionFor(published),
            RowKey = rowKey,
            Source = source,
            SourceType = SourceType.Channel,
            Url = url ?? $"https://t.me/{source}/1",
            Text = text ?? new string('x', 100),
            PublishedAt = published,
            Status = status,
            Score = score,
            Topic = "Тема",
            Reason = "Причина",
            MessageCount = 1,
            DuplicateOf = duplicateOf,
        };
    }
}
