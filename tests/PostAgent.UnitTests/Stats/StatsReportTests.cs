using PostAgent.Shared.Stats;
using PostAgent.Stats;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Stats;

public sealed class StatsReportTests
{
    private static DailyStats Day(string day, int collected, int scored, int interesting, double average, SourceStats[] sources, TopicStats[]? topics = null) =>
        new(day, collected, scored, interesting, 0, average, sources, topics ?? [], []);

    [Fact]
    public void Build_WithSeveralDays_SumsThemAndWeightsAverageByScoredPosts()
    {
        // Arrange
        var first = Day(Any.String(), Any.Int(0, 500), Any.Int(1, 500), Any.Int(0, 100), Any.Double(0, 10), []);
        var second = Day(Any.String(), Any.Int(0, 500), Any.Int(1, 500), Any.Int(0, 100), Any.Double(0, 10), []);

        // Act
        var report = StatsReport.Build([first, second], []);

        // Assert
        Assert.Equivalent(new
        {
            Days = 2,
            Collected = first.Collected + second.Collected,
            Scored = first.Scored + second.Scored,
            Interesting = first.Interesting + second.Interesting,
        }, report);
        var weighted = ((first.AverageScore * first.Scored) + (second.AverageScore * second.Scored)) / (first.Scored + second.Scored);
        Assert.Equal(weighted, report.AverageScore, precision: 9);
    }

    [Fact]
    public void Build_WithSources_RanksOnlyThoseWithEnoughPostsByShareOfInterestingOnes()
    {
        // Act
        var report = StatsReport.Build(
        [
            Day("a", 0, 0, 0, 0, [new("good", 4, 5.0, 4), new("rare", 3, 9.0, 3), new("bad", 6, 2.0, 0)]),
            Day("b", 0, 0, 0, 0, [new("good", 4, 7.0, 3), new("tiny", 2, 9.0, 2)]),
        ], []);

        // Assert
        Assert.Equal(["good", "bad"], report.Best.Select(s => s.Source)); // "rare" has 3 posts, "tiny" 2
        Assert.Equivalent(new { Posts = 8, Interesting = 7, AverageScore = 6.0 }, report.Best[0]);
        Assert.Equal("bad", report.Weakest[0].Source);
    }

    [Fact]
    public void Build_WithTopics_SumsThemAcrossDaysMostFrequentFirst()
    {
        // Act
        var report = StatsReport.Build(
        [
            Day("a", 0, 0, 0, 0, [], [new("google", 3, 6.0), new("seo", 1, 4.0)]),
            Day("b", 0, 0, 0, 0, [], [new("google", 2, 8.0)]),
        ], []);

        // Assert
        Assert.Equivalent(new { Topic = "google", Posts = 5 }, report.Topics[0]);
    }

    [Fact]
    public void Build_WithUsage_SumsTokensPerPurpose()
    {
        // Arrange
        UsageDay first = new(Any.String(), "chat", Any.Int(0, 100), Any.Int(0, 100_000), Any.Int(0, 10_000));
        UsageDay second = new(Any.String(), "chat", Any.Int(0, 100), Any.Int(0, 100_000), Any.Int(0, 10_000));
        UsageDay other = new(Any.String(), "scoring", Any.Int(0, 100), Any.Int(0, 100_000), Any.Int(0, 10_000));

        // Act
        var report = StatsReport.Build([], [first, second, other]);

        // Assert
        Assert.Equal(2, report.Usage.Count);
        Assert.Equal(
            new UsageTotal("chat", first.Calls + second.Calls, first.InputTokens + second.InputTokens, first.OutputTokens + second.OutputTokens),
            report.Usage.Single(u => u.Purpose == "chat"));
    }
}
