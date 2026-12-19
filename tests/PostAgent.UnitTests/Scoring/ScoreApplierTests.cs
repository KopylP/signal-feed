using PostAgent.Scoring;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Scoring;

public sealed class ScoreApplierTests
{
    private static readonly PostScore[] TwoScores =
    [
        new("src_1", 9, "AI", "Нові цифри", null),
        new("src_2", 3, "AI", "Те саме", "src_1"),
    ];

    [Fact]
    public void Apply_WhenEveryPostHasScore_FillsPostsAndMarksThemScored()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Unscored("src_1"), PostFactory.Unscored("src_2")];
        Assert.All(posts, p => Assert.Equivalent(new { Status = PostStatus.New, Score = (int?)null }, p));

        // Act
        var missing = ScoreApplier.Apply(posts, TwoScores);

        // Assert
        Assert.Empty(missing);
        Assert.Equivalent(new { Status = PostStatus.Scored, Score = (int?)9, Topic = "AI", Reason = "Нові цифри", DuplicateOf = (string?)null }, posts[0]);
        Assert.Equivalent(new { Status = PostStatus.Scored, Score = (int?)3, DuplicateOf = "src_1" }, posts[1]);
    }

    [Fact]
    public void Apply_WhenModelSkippedPost_ReportsItAndLeavesItUntouched()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Unscored("src_1"), PostFactory.Unscored("src_3")];

        // Act
        var missing = ScoreApplier.Apply(posts, TwoScores);

        // Assert
        Assert.Equal(["src_3"], missing);
        Assert.Equivalent(new { Status = PostStatus.New, Score = (int?)null }, posts[1]);
    }

    [Fact]
    public void Apply_WhenAnswerNamesUnknownPost_IgnoresIt()
    {
        // Arrange
        var post = PostFactory.Unscored("src_1");

        // Act
        var missing = ScoreApplier.Apply([post], TwoScores);

        // Assert
        Assert.Empty(missing);
        Assert.Equal(PostStatus.Scored, post.Status);
    }

    [Fact]
    public void Apply_WhenScoreIsOutOfRangeAndPostDuplicatesItself_ClampsScoreAndDropsDuplicate()
    {
        // Arrange
        var post = PostFactory.Unscored("src_1");

        // Act
        ScoreApplier.Apply([post], [new PostScore("src_1", 42, "T", "R", "src_1")]);

        // Assert
        Assert.Equivalent(new { Score = (int?)10, DuplicateOf = (string?)null }, post);
    }

    [Fact]
    public void Apply_WhenDuplicateIsOfPostOutsideBatch_DropsDuplicate()
    {
        // Arrange: src_2 duplicates src_1, which is not in this batch
        var post = PostFactory.Unscored("src_2");

        // Act
        ScoreApplier.Apply([post], TwoScores);

        // Assert
        Assert.Null(post.DuplicateOf);
    }
}
