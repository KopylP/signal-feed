using PostAgent.Shared.Posts;
using PostAgent.Shared.Posts.Infrastructure;

namespace PostAgent.Tests.Shared.Posts;

public sealed class PostColumnsTests
{
    [Fact]
    public void All_fields_select_every_column()
    {
        Assert.Null(PostColumns.For(PostFields.All));
    }

    [Fact]
    public void Without_embedding_keeps_the_text_and_leaves_out_only_the_vector()
    {
        var columns = PostColumns.For(PostFields.WithoutEmbedding);

        Assert.NotNull(columns);
        Assert.DoesNotContain(nameof(PostEntity.Embedding), columns);
        Assert.Contains(nameof(PostEntity.Text), columns);
        Assert.Contains(nameof(PostEntity.PublishedAt), columns);
    }

    [Fact]
    public void Metadata_leaves_out_the_text_and_the_vector_but_keeps_scores_marks_and_links()
    {
        var columns = PostColumns.For(PostFields.Metadata);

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
