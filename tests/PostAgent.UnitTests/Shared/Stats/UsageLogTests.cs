using PostAgent.Shared.Stats;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Stats;

public sealed class UsageLogTests
{
    private static readonly DateOnly Day = new(2026, 11, 24);

    [Fact]
    public void Add_ForSameDayAndPurpose_SumsAndKeepsOtherPurposesApart()
    {
        // Arrange
        var (chatIn, chatOut, scoringIn, scoringOut, moreIn, moreOut) =
            (Any.Long(0, 100_000), Any.Long(0, 10_000), Any.Long(0, 100_000), Any.Long(0, 10_000), Any.Long(0, 100_000), Any.Long(0, 10_000));
        var rows = UsageLog.Add(UsageLog.Add([], Day, "chat", chatIn, chatOut), Day, "scoring", scoringIn, scoringOut);

        // Act
        rows = UsageLog.Add(rows, Day, "chat", moreIn, moreOut);

        // Assert
        Assert.Equivalent(new[]
        {
            new UsageDay("2026-11-24", "chat", 2, chatIn + moreIn, chatOut + moreOut),
            new UsageDay("2026-11-24", "scoring", 1, scoringIn, scoringOut),
        }, rows);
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
