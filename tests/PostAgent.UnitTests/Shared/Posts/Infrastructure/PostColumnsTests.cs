using PostAgent.Shared.Posts;
using PostAgent.Shared.Posts.Infrastructure;

namespace PostAgent.UnitTests.Shared.Posts.Infrastructure;

public sealed class PostColumnsTests
{
    [Fact]
    public void For_WhenAllFieldsAreAsked_SelectsEveryColumn()
    {
        // Act
        var columns = PostColumns.For(PostFields.All);

        // Assert
        Assert.Null(columns);
    }

    [Fact]
    public void For_WhenEmbeddingIsNotAsked_LeavesOutOnlyVector()
    {
        // Act
        var columns = PostColumns.For(PostFields.WithoutEmbedding);

        // Assert
        Assert.NotNull(columns);
        Assert.DoesNotContain(nameof(PostEntity.Embedding), columns);
        Assert.Contains(nameof(PostEntity.Text), columns);
        Assert.Contains(nameof(PostEntity.PublishedAt), columns);
    }

    [Fact]
    public void For_WhenMetadataIsAsked_LeavesOutTextAndVectorButKeepsScoresMarksAndLinks()
    {
        // Act
        var columns = PostColumns.For(PostFields.Metadata);

        // Assert
        Assert.NotNull(columns);
        Assert.DoesNotContain(nameof(PostEntity.Embedding), columns);
        Assert.DoesNotContain(nameof(PostEntity.Text), columns);
        Assert.DoesNotContain(nameof(PostEntity.ETag), columns);
        Assert.Contains(nameof(PostEntity.PartitionKey), columns);
        Assert.Contains(nameof(PostEntity.RowKey), columns);
        Assert.Contains(nameof(PostEntity.Score), columns);
        Assert.Contains(nameof(PostEntity.AlertedAt), columns);
        Assert.Contains(nameof(PostEntity.Url), columns);
    }
}
