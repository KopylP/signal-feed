using PostAgent.Shared.Posts;

namespace PostAgent.TestKit;

public static class PostFactory
{
    public static PostEntity Scored(string rowKey = "src_1", int score = 5, double hoursAgo = 1, string source = "src") =>
        Create(rowKey, hoursAgo, source, PostStatus.Scored, score);

    public static PostEntity Unscored(string rowKey = "src_1", double hoursAgo = 1, string source = "src") =>
        Create(rowKey, hoursAgo, source, PostStatus.New, score: null);

    private static PostEntity Create(string rowKey, double hoursAgo, string source, PostStatus status, int? score)
    {
        var published = TestClock.Now.AddHours(-hoursAgo);
        return new PostEntity
        {
            PartitionKey = PostEntity.PartitionFor(published),
            RowKey = rowKey,
            Source = source,
            SourceType = SourceType.Channel,
            Url = $"https://t.me/{source}/1",
            Text = new string('x', 100),
            PublishedAt = published,
            Status = status,
            Score = score,
            Topic = "Тема",
            Reason = "Причина",
            MessageCount = 1,
        };
    }
}
