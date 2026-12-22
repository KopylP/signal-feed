using Azure.Data.Tables;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Posts.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Posts.Infrastructure;

public sealed class PostRowTests
{
    private static PostEntity WithEveryFieldSet()
    {
        var post = PostFactory.FromGroup(messages: 7, status: PostStatus.Sent, alertedAt: TestClock.Now);
        post.PostId = Any.Int(1, 1000);
        post.Author = Any.String("author");
        post.DuplicateOf = Any.String("original");
        post.WatchAlertedAt = TestClock.Now.AddMinutes(-5);
        post.Embedding = [1, 2, 3, 4];
        return post;
    }

    [Fact]
    public void ToPost_OfRowMadeFromPost_ReturnsSamePost()
    {
        // Arrange
        var post = WithEveryFieldSet();

        // Act
        var read = PostRow.ToPost(PostRow.From(post));

        // Assert
        Assert.Equivalent(post, read, strict: true);
    }

    // A property added to PostEntity and forgotten in PostRow would be lost silently.
    [Fact]
    public void From_ForPostWithEveryFieldSet_WritesEveryPropertyButETag()
    {
        // Arrange
        var properties = typeof(PostEntity).GetProperties().Select(p => p.Name).Where(n => n != nameof(PostEntity.ETag)).Order();

        // Act
        var row = PostRow.From(WithEveryFieldSet());

        // Assert
        Assert.Equal(properties, row.Where(c => c.Value is not null).Select(c => c.Key).Order());
    }

    // The columns a stage of an earlier version wrote, or a read selected, are not all there.
    [Fact]
    public void ToPost_WhenColumnsAreMissing_KeepsDefaults()
    {
        // Act
        var post = PostRow.ToPost(new TableEntity("2026-12-01", "seo_1"));

        // Assert
        Assert.Equivalent(new PostEntity { PartitionKey = "2026-12-01", RowKey = "seo_1" }, post, strict: true);
    }
}
