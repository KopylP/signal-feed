using PostAgent.Shared.Stats;

namespace PostAgent.UnitTests.Shared.Stats;

public sealed class UsageLogTests
{
    private static readonly DateOnly Day = new(2026, 11, 24);

    [Fact]
    public void Add_ForSameDayAndPurpose_SumsAndKeepsOtherPurposesApart()
    {
        // Arrange
        var rows = UsageLog.Add(UsageLog.Add([], Day, "chat", 100, 10), Day, "scoring", 7, 1);

        // Act
        rows = UsageLog.Add(rows, Day, "chat", 50, 5);

        // Assert
        Assert.Equivalent(new[] { new UsageDay("2026-11-24", "chat", 2, 150, 15), new UsageDay("2026-11-24", "scoring", 1, 7, 1) }, rows);
    }

    [Fact]
    public void Add_WhenDayIsOlderThanKeptPeriod_ForgetsIt()
    {
        // Arrange
        var rows = UsageLog.Add([], Day.AddDays(-UsageLog.KeepDays), "chat", 1, 1);

        // Act
        rows = UsageLog.Add(rows, Day, "chat", 1, 1);

        // Assert
        Assert.Equal(["2026-11-24"], rows.Select(r => r.Day));
    }
}
