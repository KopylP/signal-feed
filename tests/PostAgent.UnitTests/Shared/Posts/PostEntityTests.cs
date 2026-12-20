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

    // TestClock.Now is 08:00 UTC, so the cutoff day (yesterday) starts 32 hours before it.
    [Theory]
    [InlineData(33, 24 * 30, true)]
    [InlineData(0, 32, false)]
    public void PartitionFor_WithOneDayRetention_PutsOnlyOlderDaysBeforeCutoff(int minHoursAgo, int maxHoursAgo, bool deleted)
    {
        // Arrange
        var hoursAgo = Any.Int(minHoursAgo, maxHoursAgo);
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
        var (topic, reason) = (Any.String("Тема"), Any.String("Причина"));

        // Act
        post.ApplyScore(new PostScore("src_1", Any.Int(11, 1000), topic, reason, null), Batch);

        // Assert
        Assert.Equivalent(new { Score = (int?)10, Status = PostStatus.Scored, Topic = topic, Reason = reason }, post);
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
        post.ApplyScore(new PostScore("src_1", Any.Int(0, 10), Any.String(), Any.String(), duplicateOf), Batch);

        // Assert
        Assert.Equal(expected, post.DuplicateOf);
    }
}
