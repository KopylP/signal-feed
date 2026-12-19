using PostAgent.Shared.Posts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Posts;

public sealed class PostEntityTests
{
    private static readonly IReadOnlySet<string> Batch = new HashSet<string> { "src_1", "src_2" };

    [Fact]
    public void PartitionFor_ForLocalTime_ReturnsUtcDateOfPublication()
    {
        // 01:30 at UTC+3 on 24 November is 22:30 on 23 November in UTC.
        // Act
        var partition = PostEntity.PartitionFor(new DateTimeOffset(2026, 11, 24, 1, 30, 0, TimeSpan.FromHours(3)));

        // Assert
        Assert.Equal("2026-11-23", partition);
    }

    [Theory]
    [InlineData(48, true)]
    [InlineData(20, false)]
    public void PartitionFor_WithOneDayRetention_PutsOnlyOlderDaysBeforeCutoff(int hoursAgo, bool deleted)
    {
        // Arrange
        var cutoff = PostEntity.PartitionFor(TestClock.Now.AddDays(-1));

        // Act
        var partition = PostEntity.PartitionFor(TestClock.Now.AddHours(-hoursAgo));

        // Assert
        Assert.Equal(deleted, string.CompareOrdinal(partition, cutoff) < 0);
    }

    [Fact]
    public void ApplyScore_WhenScoreIsAboveTen_ClampsItAndMarksPostScored()
    {
        // Arrange
        var post = PostFactory.Unscored("src_1");

        // Act
        post.ApplyScore(new PostScore("src_1", 42, "T", "R", null), Batch);

        // Assert
        Assert.Equivalent(new { Score = (int?)10, Status = PostStatus.Scored, Topic = "T", Reason = "R" }, post);
    }

    [Theory]
    [InlineData("src_2", "src_2")]   // another post of the batch
    [InlineData("src_1", null)]      // a reference to itself
    [InlineData("вигаданий", null)]  // an id that is not in the batch
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ApplyScore_ForDuplicateOf_KeepsItOnlyForAnotherPostOfBatch(string? duplicateOf, string? expected)
    {
        // Arrange
        var post = PostFactory.Unscored("src_1");

        // Act
        post.ApplyScore(new PostScore("src_1", 5, "T", "R", duplicateOf), Batch);

        // Assert
        Assert.Equal(expected, post.DuplicateOf);
    }
}
