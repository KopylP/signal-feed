using PostAgent.Shared.Posts;

namespace PostAgent.TestKit;

// Posts as the pipeline leaves them, published an hour ago. What a test does not name is any value (ADR-0033): a new row key, source,
// score (0 to 10), topic, reason and a 100-character text, so a test passes only through what it sets.
public static class PostFactory
{
    public const int TextLength = 100;

    public static PostEntity Scored(string? rowKey = null, int? score = null, double hoursAgo = 1, string? source = null,
        string? duplicateOf = null, string? text = null, string? url = null) =>
        Create(rowKey, hoursAgo, source, PostStatus.Scored, score ?? AnyScore(), duplicateOf, text, url);

    public static PostEntity Unscored(string? rowKey = null, double hoursAgo = 1, string? source = null, string? text = null) =>
        Create(rowKey, hoursAgo, source, PostStatus.New, score: null, text: text);

    // A near-duplicate the deduplication stage passed on: Scored with no score of its own (ADR-0023).
    public static PostEntity Duplicate(string? rowKey, string of, int? score = null, double hoursAgo = 1) =>
        Create(rowKey, hoursAgo, source: null, PostStatus.Scored, score, duplicateOf: of);

    public static PostEntity Sent(string? rowKey = null, int? score = null, double hoursAgo = 1) =>
        Create(rowKey, hoursAgo, source: null, PostStatus.Sent, score ?? AnyScore());

    // A bundle of group messages (SourceType.Group): what group alerts are chosen from.
    public static PostEntity FromGroup(string? rowKey = null, int score = 9, double hoursAgo = 1, string? source = null,
        int messages = 1, PostStatus status = PostStatus.Scored, DateTimeOffset? alertedAt = null, string? text = null)
    {
        var post = Create(rowKey, hoursAgo, source, status, score, text: text);
        post.SourceType = SourceType.Group;
        post.MessageCount = messages;
        post.AlertedAt = alertedAt;
        return post;
    }

    private static int AnyScore() => Any.Int(0, 10);

    private static PostEntity Create(string? rowKey, double hoursAgo, string? source, PostStatus status, int? score,
        string? duplicateOf = null, string? text = null, string? url = null)
    {
        var published = TestClock.Now.AddHours(-hoursAgo);
        source ??= Any.String("source");
        return new PostEntity
        {
            PartitionKey = PostEntity.PartitionFor(published),
            RowKey = rowKey ?? Any.String($"{source}_"),
            Source = source,
            SourceType = SourceType.Channel,
            Url = url ?? $"https://t.me/{source}/{Any.Of<int>()}",
            Text = text ?? Any.Text(TextLength),
            PublishedAt = published,
            Status = status,
            Score = score,
            Topic = Any.String("Тема"),
            Reason = Any.String("Причина"),
            MessageCount = 1,
            DuplicateOf = duplicateOf,
        };
    }
}
