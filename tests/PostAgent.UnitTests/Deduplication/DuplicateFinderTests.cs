using PostAgent.Deduplication;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Deduplication;

public sealed class DuplicateFinderTests
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(3);

    private static PostEntity NewPost(string rowKey, double hoursAgo, float[] vector, int messages = 1) =>
        WithVector(PostFactory.Unscored(rowKey, hoursAgo), vector, messages);

    private static PostEntity ScoredPost(string rowKey, double hoursAgo, float[] vector) =>
        WithVector(PostFactory.Scored(rowKey, hoursAgo: hoursAgo), vector, messages: 1);

    private static PostEntity WithVector(PostEntity post, float[] vector, int messages)
    {
        post.Embedding = PostVectors.ToBytes(vector);
        post.MessageCount = messages;
        return post;
    }

    [Fact]
    public void Mark_WhenNewPostReadsLikeEarlierOne_MarksItDuplicateAndTakesItOutOfScoring()
    {
        // Arrange
        var earlier = ScoredPost("old", hoursAgo: 3, [1, 0]);
        var repeat = NewPost("new", hoursAgo: 1, [0.99f, 0.05f]);
        Assert.Equivalent(new { DuplicateOf = (string?)null, Status = PostStatus.New }, repeat);

        // Act
        var duplicates = DuplicateFinder.Mark([repeat], [earlier, repeat], threshold: 0.9, Window);

        // Assert
        Assert.Same(repeat, Assert.Single(duplicates));
        Assert.Equivalent(new { DuplicateOf = "old", Status = PostStatus.Scored }, repeat);
    }

    [Fact]
    public void Mark_WhenPostIsOnlyOnRelatedSubject_LeavesIt()
    {
        // Arrange
        var earlier = NewPost("old", hoursAgo: 5, [1, 0]);
        var related = NewPost("new", hoursAgo: 1, [0.7f, 0.7f]);

        // Act
        var duplicates = DuplicateFinder.Mark([related], [earlier, related], threshold: 0.9, Window);

        // Assert
        Assert.Empty(duplicates);
        Assert.Equivalent(new { DuplicateOf = (string?)null, Status = PostStatus.New }, related);
    }

    [Fact]
    public void Mark_WhenPostsArePublishedFurtherApartThanWindow_NeverComparesThem()
    {
        // Arrange
        var earlier = ScoredPost("old", hoursAgo: 5, [1, 0]);
        var repeat = NewPost("new", hoursAgo: 1, [1, 0]);

        // Act
        var duplicates = DuplicateFinder.Mark([repeat], [earlier, repeat], threshold: 0.9, Window);

        // Assert
        Assert.Empty(duplicates);
    }

    [Fact]
    public void Mark_WhenPostsAreGroupBundles_NeverComparesThem()
    {
        // Arrange
        var earlier = NewPost("old", hoursAgo: 2, [1, 0], messages: 4);
        var bundle = NewPost("new", hoursAgo: 1, [1, 0], messages: 4);

        // Act
        var duplicates = DuplicateFinder.Mark([bundle], [earlier, bundle], threshold: 0.9, Window);

        // Assert
        Assert.Empty(duplicates);
    }

    [Fact]
    public void Mark_WhenStoredPostWasPublishedLater_TreatsStoredOneAsOriginal()
    {
        // Arrange
        var repost = NewPost("repost", hoursAgo: 1, [1, 0]);
        var original = NewPost("original", hoursAgo: 2, [1, 0]);

        // Act
        var duplicates = DuplicateFinder.Mark([original], [repost, original], threshold: 0.9, Window);

        // Assert
        Assert.Same(original, Assert.Single(duplicates));
        Assert.Equal("repost", original.DuplicateOf);
    }

    [Fact]
    public void Mark_WhenBatchHoldsAlikePosts_KeepsEarliestAndMarksOthersDuplicatesOfIt()
    {
        // Arrange
        var first = NewPost("a", hoursAgo: 3, [1, 0]);
        var second = NewPost("b", hoursAgo: 2, [1, 0]);
        var third = NewPost("c", hoursAgo: 1, [1, 0]);

        // Act
        var duplicates = DuplicateFinder.Mark([third, second, first], [first, second, third], threshold: 0.9, Window);

        // Assert
        Assert.Equal(["b", "c"], duplicates.Select(p => p.RowKey));
        Assert.All(duplicates, p => Assert.Equal("a", p.DuplicateOf));
        Assert.Null(first.DuplicateOf);
    }
}
