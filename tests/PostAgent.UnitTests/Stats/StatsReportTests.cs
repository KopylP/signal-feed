using PostAgent.Shared.Stats;
using PostAgent.Stats;

namespace PostAgent.UnitTests.Stats;

public sealed class StatsReportTests
{
    private static DailyStats Day(string day, int collected, int scored, int interesting, double average, SourceStats[] sources, TopicStats[]? topics = null) =>
        new(day, collected, scored, interesting, 0, average, sources, topics ?? [], []);

    [Fact]
    public void Build_WithSeveralDays_SumsThemAndWeightsAverageByScoredPosts()
    {
        // Act
        var report = StatsReport.Build([Day("a", 10, 10, 2, 4.0, []), Day("b", 30, 30, 9, 6.0, [])], []);

        // Assert
        Assert.Equivalent(new { Days = 2, Collected = 40, Scored = 40, Interesting = 11, AverageScore = 5.5 }, report);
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
        // Act
        var report = StatsReport.Build([], [new("a", "chat", 2, 100, 10), new("b", "chat", 1, 50, 5), new("a", "scoring", 4, 1000, 100)]);

        // Assert
        Assert.Equal(2, report.Usage.Count);
        Assert.Equal(new UsageTotal("chat", 3, 150, 15), report.Usage.Single(u => u.Purpose == "chat"));
    }
}
