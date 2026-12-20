using PostAgent.Digest;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Digest;

public sealed class DigestSelectorTests
{
    [Fact]
    public void Build_OnNormalDay_TakesBestPostsByScoreThenNewerFirst()
    {
        // Arrange
        PostEntity[] posts =
        [
            PostFactory.Scored("a", score: 9, hoursAgo: 5),
            PostFactory.Scored("b", score: 8, hoursAgo: 4),
            PostFactory.Scored("c", score: 8, hoursAgo: 2),
            PostFactory.Scored("d", score: 7, hoursAgo: 3),
            PostFactory.Scored("e", score: 3, hoursAgo: 1),
        ];

        // Act
        var items = DigestSelector.Build(posts, OptionsFactory.Default(o => o.DigestSize = 3), TestClock.Now);

        // Assert
        Assert.Equal(["a", "c", "b"], items.Select(i => i.Post.RowKey));
        Assert.All(items, i => Assert.True(i.IsInteresting));
    }

    [Fact]
    public void Build_WhenNoPostReachesThreshold_ReturnsBestMarkedNotInteresting()
    {
        // Arrange
        var threshold = Any.Int(2, 10);
        var lower = Any.Int(0, threshold - 2);
        PostEntity[] posts = [PostFactory.Scored("a", score: lower), PostFactory.Scored("b", score: Any.Int(lower + 1, threshold - 1))];

        // Act
        var items = DigestSelector.Build(posts, OptionsFactory.Default(o => o.InterestingThreshold = threshold), TestClock.Now);

        // Assert
        Assert.Equal(["b", "a"], items.Select(i => i.Post.RowKey));
        Assert.All(items, i => Assert.False(i.IsInteresting));
    }

    [Fact]
    public void Build_WhenScoreReachesThreshold_MarksPostInteresting()
    {
        // Arrange
        var threshold = Any.Int(0, 10);
        PostEntity[] posts = [PostFactory.Scored(score: Any.OneOf(threshold, Any.Int(threshold, 10)))];

        // Act
        var items = DigestSelector.Build(posts, OptionsFactory.Default(o => o.InterestingThreshold = threshold), TestClock.Now);

        // Assert
        Assert.True(Assert.Single(items).IsInteresting);
    }

    [Fact]
    public void Build_WhenThereAreNoPosts_ReturnsEmptyDigest()
    {
        // Act
        var items = DigestSelector.Build([], OptionsFactory.Default(), TestClock.Now);

        // Assert
        Assert.Empty(items);
    }

    [Fact]
    public void Build_WhenPostIsDuplicate_DropsIt()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Scored("a"), PostFactory.Duplicate("b", of: "a", score: Any.Int(0, 10))];

        // Act
        var items = DigestSelector.Build(posts, OptionsFactory.Default(), TestClock.Now);

        // Assert
        Assert.Equal(["a"], items.Select(i => i.Post.RowKey));
    }

    [Fact]
    public void Build_WhenNothingInLast26Hours_FallsBackTo48Hours()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Scored("old", hoursAgo: Any.Double(26.5, 47.5)), PostFactory.Scored("older", hoursAgo: Any.Double(48.5, 96))];

        // Act
        var items = DigestSelector.Build(posts, OptionsFactory.Default(), TestClock.Now);

        // Assert
        Assert.Equal(["old"], items.Select(i => i.Post.RowKey));
    }

    [Fact]
    public void Build_WhenThereArePostsInLast24Hours_DoesNotFallBackTo48Hours()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Scored("fresh", hoursAgo: Any.Double(0.1, 23.9)), PostFactory.Scored("old", hoursAgo: Any.Double(26.5, 47.5))];

        // Act
        var items = DigestSelector.Build(posts, OptionsFactory.Default(), TestClock.Now);

        // Assert
        Assert.Equal(["fresh"], items.Select(i => i.Post.RowKey));
    }

    [Fact]
    public void Build_WhenPostIsPublishedJustBeforePreviousDigest_KeepsIt()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Scored("fresh", score: 2, hoursAgo: 2), PostFactory.Scored("late", score: 9, hoursAgo: 25)];

        // Act
        var items = DigestSelector.Build(posts, OptionsFactory.Default(), TestClock.Now);

        // Assert
        Assert.Equal(["late", "fresh"], items.Select(i => i.Post.RowKey));
    }

    [Fact]
    public void Build_WhenPostsAreNotScored_IgnoresThem()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Unscored("new"), PostFactory.Sent("sent"), PostFactory.Scored("ok")];

        // Act
        var items = DigestSelector.Build(posts, OptionsFactory.Default(), TestClock.Now);

        // Assert
        Assert.Equal(["ok"], items.Select(i => i.Post.RowKey));
    }

    [Fact]
    public void CountSkipped_WhenPostsDidNotMakeIt_CountsThemByReason()
    {
        // Arrange
        PostEntity[] posts =
        [
            PostFactory.Scored("top", score: 9),
            PostFactory.Duplicate("copy", of: "top", score: 4),
            PostFactory.Scored("weak1", score: 2),
            PostFactory.Scored("weak2", score: 1),
            PostFactory.Sent("sent", score: 8),
        ];
        var items = DigestSelector.Build(posts, OptionsFactory.Default(o => o.DigestSize = 1), TestClock.Now);

        // Act
        var skipped = DigestSelector.CountSkipped(posts, items, TestClock.Now);

        // Assert
        Assert.Equal(new DigestSkipped(Duplicates: 1, Other: 2), skipped);
    }

    [Fact]
    public void CountSkipped_WhenDuplicateWasKeptFromScoring_CountsItAsDuplicate()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Scored("a"), PostFactory.Duplicate("copy", of: "a")];
        var items = DigestSelector.Build(posts, OptionsFactory.Default(), TestClock.Now);

        // Act
        var skipped = DigestSelector.CountSkipped(posts, items, TestClock.Now);

        // Assert
        Assert.Equal(new DigestSkipped(Duplicates: 1, Other: 0), skipped);
    }

    [Fact]
    public void CountSkipped_WhenEveryCandidateIsInDigest_ReturnsNone()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Scored(), PostFactory.Scored()];
        var items = DigestSelector.Build(posts, OptionsFactory.Default(), TestClock.Now);

        // Act
        var skipped = DigestSelector.CountSkipped(posts, items, TestClock.Now);

        // Assert
        Assert.Equal(DigestSkipped.None, skipped);
    }

    [Fact]
    public void CountUnscored_Always_CountsOnlyNewPostsPastScoringGraceInsideDigestWindow()
    {
        // Arrange
        PostEntity[] posts =
        [
            PostFactory.Unscored(hoursAgo: Any.Double(2.1, 25.9)),              // stuck
            PostFactory.Unscored(hoursAgo: Any.Double(0, 1.9)),                 // just collected
            PostFactory.Unscored(hoursAgo: Any.Double(26.1, 48)),               // before the last digest
            PostFactory.Scored(hoursAgo: Any.Double(2.1, 25.9)),
        ];

        // Act
        var unscored = DigestSelector.CountUnscored(posts, TestClock.Now);

        // Assert
        Assert.Equal(1, unscored);
    }
}
