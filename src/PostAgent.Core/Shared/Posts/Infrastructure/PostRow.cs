using Azure.Data.Tables;

namespace PostAgent.Shared.Posts.Infrastructure;

// A post as a row of the Posts table: one column per property, named after it, enums by name. A column that is not in the row (the read
// did not select it, or the post is older than the column) leaves the default of PostEntity.
public static class PostRow
{
    public static TableEntity From(PostEntity post) => new(post.PartitionKey, post.RowKey)
    {
        [nameof(PostEntity.Source)] = post.Source,
        [nameof(PostEntity.SourceType)] = post.SourceType.ToString(),
        [nameof(PostEntity.PostId)] = post.PostId,
        [nameof(PostEntity.Author)] = post.Author,
        [nameof(PostEntity.Url)] = post.Url,
        [nameof(PostEntity.Text)] = post.Text,
        [nameof(PostEntity.PublishedAt)] = post.PublishedAt,
        [nameof(PostEntity.Status)] = post.Status.ToString(),
        [nameof(PostEntity.MessageCount)] = post.MessageCount,
        [nameof(PostEntity.Score)] = post.Score,
        [nameof(PostEntity.Topic)] = post.Topic,
        [nameof(PostEntity.Reason)] = post.Reason,
        [nameof(PostEntity.DuplicateOf)] = post.DuplicateOf,
        [nameof(PostEntity.AlertedAt)] = post.AlertedAt,
        [nameof(PostEntity.WatchAlertedAt)] = post.WatchAlertedAt,
        [nameof(PostEntity.Embedding)] = post.Embedding,
    };

    public static PostEntity ToPost(TableEntity row)
    {
        var post = new PostEntity { PartitionKey = row.PartitionKey, RowKey = row.RowKey, ETag = row.ETag.ToString() };
        post.Source = row.GetString(nameof(PostEntity.Source)) ?? post.Source;
        post.SourceType = EnumOf(row, nameof(PostEntity.SourceType), post.SourceType);
        post.PostId = row.GetInt32(nameof(PostEntity.PostId)) ?? post.PostId;
        post.Author = row.GetString(nameof(PostEntity.Author));
        post.Url = row.GetString(nameof(PostEntity.Url)) ?? post.Url;
        post.Text = row.GetString(nameof(PostEntity.Text)) ?? post.Text;
        post.PublishedAt = row.GetDateTimeOffset(nameof(PostEntity.PublishedAt)) ?? post.PublishedAt;
        post.Status = EnumOf(row, nameof(PostEntity.Status), post.Status);
        post.MessageCount = row.GetInt32(nameof(PostEntity.MessageCount)) ?? post.MessageCount;
        post.Score = row.GetInt32(nameof(PostEntity.Score));
        post.Topic = row.GetString(nameof(PostEntity.Topic));
        post.Reason = row.GetString(nameof(PostEntity.Reason));
        post.DuplicateOf = row.GetString(nameof(PostEntity.DuplicateOf));
        post.AlertedAt = row.GetDateTimeOffset(nameof(PostEntity.AlertedAt));
        post.WatchAlertedAt = row.GetDateTimeOffset(nameof(PostEntity.WatchAlertedAt));
        post.Embedding = row.GetBinary(nameof(PostEntity.Embedding));
        return post;
    }

    private static T EnumOf<T>(TableEntity row, string column, T missing) where T : struct, Enum =>
        row.GetString(column) is { } name ? Enum.Parse<T>(name) : missing;
}
