using PostAgent.Shared.Posts;
using PostAgent.Shared.Stats;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Stats;

public sealed class DailyStatsBuilderTests
{
    private const string Day = "2026-11-23";
    private const int Threshold = 7;

    private static PostEntity Post(string key, int score, string source = "src", string? topic = "Google", string? duplicateOf = null)
    {
        var post = PostFactory.Scored(key, score, source: source, duplicateOf: duplicateOf);
        post.Topic = topic;
        return post;
    }

    [Fact]
    public void Build_WhenDayHasNoPosts_ReturnsNull()
    {
        // Act
        var stats = DailyStatsBuilder.Build(Day, [], Threshold);

        // Assert
        Assert.Null(stats);
    }

    [Fact]
    public void Build_ForDay_CountsCollectedScoredInterestingAndDuplicates()
    {
        // Act
        var stats = DailyStatsBuilder.Build(Day, [Post("a", 9), Post("b", 7), Post("c", 3), Post("d", 8, duplicateOf: "a"), PostFactory.Unscored("e")], Threshold)!;

        // Assert
        Assert.Equivalent(new { Day, Collected = 5, Scored = 4, Interesting = 3, Duplicates = 1, AverageScore = 6.75 }, stats);
    }

    [Fact]
    public void Build_ForSources_SumsEachAndPutsBusiestFirst()
    {
        // Act
        var stats = DailyStatsBuilder.Build(Day, [Post("a", 9, "x"), Post("b", 3, "x"), Post("c", 8, "y")], Threshold)!;

        // Assert
        Assert.Equivalent(new[] { new { Source = "x", Posts = 2, AverageScore = 6.0, Interesting = 1 }, new { Source = "y", Posts = 1, AverageScore = 8.0, Interesting = 1 } },
            stats.Sources, strict: true);
    }

    [Fact]
    public void Build_ForTopics_NormalizesCountsAndCutsThem()
    {
        // Act
        var stats = DailyStatsBuilder.Build(Day,
            [Post("a", 9, topic: "  Google   Update "), Post("b", 5, topic: "google update"), Post("c", 5, topic: new string('я', 200)), Post("d", 5, topic: null)],
            Threshold)!;

        // Assert
        Assert.Equal(2, stats.Topics.Count);
        Assert.Equivalent(new { Topic = "google update", Posts = 2, AverageScore = 7.0 }, stats.Topics.Single(t => t.Topic == "google update"));
        Assert.All(stats.Topics, t => Assert.True(t.Topic.Length <= 60));
    }

    [Fact]
    public void Build_ForTopPosts_TakesHighestScoredNeverDuplicate()
    {
        // Act
        var stats = DailyStatsBuilder.Build(Day, Enumerable.Range(1, 8).Select(i => Post("p" + i, i)).Append(Post("dup", 10, duplicateOf: "p8")), Threshold)!;

        // Assert
        Assert.Equal(["p8", "p7", "p6", "p5", "p4"], stats.Top.Select(t => t.PostId));
    }

    [Fact]
    public void Build_WhenThereAreManySourcesAndTopics_CapsLists()
    {
        // Act
        var stats = DailyStatsBuilder.Build(Day, Enumerable.Range(1, 60).Select(i => Post("p" + i, 5, source: "s" + i, topic: "t" + i)), Threshold)!;

        // Assert
        Assert.Equal((DailyStatsBuilder.MaxSources, DailyStatsBuilder.MaxTopics), (stats.Sources.Count, stats.Topics.Count));
    }
}
