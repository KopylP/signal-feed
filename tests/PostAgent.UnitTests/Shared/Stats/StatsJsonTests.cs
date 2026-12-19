using PostAgent.Shared.Stats;

namespace PostAgent.UnitTests.Shared.Stats;

public sealed class StatsJsonTests
{
    [Fact]
    public void TryParse_WhenBlobIsDamaged_ReturnsNull()
    {
        // Act
        var stats = StatsJson.TryParse<DailyStats>("not json");

        // Assert
        Assert.Null(stats);
    }

    [Fact]
    public void TryParse_WhenJsonIsOfAnotherShape_ReturnsNull()
    {
        // Act
        var usage = StatsJson.TryParse<List<UsageDay>>("{\"a\":1}");

        // Assert
        Assert.Null(usage);
    }

    [Fact]
    public void TryParse_WhenListIsEmpty_ReturnsEmptyList()
    {
        // Act
        var usage = StatsJson.TryParse<List<UsageDay>>("[]");

        // Assert
        Assert.Empty(Assert.IsType<List<UsageDay>>(usage));
    }
}
