using PostAgent.Shared.Stats;
using PostAgent.Stats;

namespace PostAgent.UnitTests.Stats;

public sealed class StatsMessageTests
{
    private static StatsReport Report(IReadOnlyList<SourceRank>? best = null, IReadOnlyList<TopicStats>? topics = null, IReadOnlyList<UsageTotal>? usage = null) =>
        new(7, 400, 380, 50, 4.84, best ?? [], best ?? [], topics ?? [], usage ?? []);

    [Fact]
    public void Format_WhenEveryAskedDayHasData_ShowsTotalsWithShareOfInterestingPosts()
    {
        // Act
        var text = StatsMessage.Format(Report(), 7);

        // Assert
        Assert.Contains("Статистика", text);
        Assert.Contains("Постів 400 · оцінено 380 · цікавих 50 (13%) · середня оцінка 4.8", text);
        Assert.DoesNotContain("з 7", text);
    }

    [Fact]
    public void Format_WhenSomeDaysHaveNoData_SaysHowManyHave()
    {
        // Act
        var text = StatsMessage.Format(Report() with { Days = 3 }, 7);

        // Assert
        Assert.Contains("3 дні з 7", text);
    }

    [Fact]
    public void Format_WhenNamesAndTopicsComeFromChannels_EscapesThem()
    {
        // Act
        var text = StatsMessage.Format(Report(best: [new SourceRank("<b>evil", 10, 5, 7.0)], topics: [new TopicStats("<script>", 3, 5.0)]), 7);

        // Assert
        Assert.DoesNotContain("<b>evil", text);
        Assert.DoesNotContain("<script>", text);
        Assert.Contains("&lt;b&gt;evil", text);
    }

    [Fact]
    public void Format_WithUsage_ShortensTokensAndNamesPurposesForReader()
    {
        // Act
        var text = StatsMessage.Format(Report(usage: [new UsageTotal("scoring", 12, 1_234_567, 98_000), new UsageTotal("chat", 3, 900, 50)]), 7);

        // Assert
        Assert.Contains("оцінювання і дайджест: 1.2M / 98.0K, 12", text);
        Assert.Contains("чат: 900 / 50, 3", text);
    }

    [Theory]
    [InlineData(7, "Токени</b> за 7 днів")]
    [InlineData(90, "Токени</b> за 30 днів")] // the usage is kept for 30 days only
    public void Format_WithUsage_NamesSpanTokensReallyCover(int requested, string label)
    {
        // Act
        var text = StatsMessage.Format(Report(usage: [new UsageTotal("chat", 1, 1, 1)]), requested);

        // Assert
        Assert.Contains(label, text);
    }

    [Theory]
    [InlineData(1, "день")]
    [InlineData(3, "дні")]
    [InlineData(7, "днів")]
    [InlineData(11, "днів")]
    [InlineData(21, "день")]
    public void Empty_ForNumberOfDays_UsesCorrectUkrainianForm(int days, string word)
    {
        // Act
        var text = StatsMessage.Empty(days);

        // Assert
        Assert.Contains($"{days} {word}", text);
    }
}
