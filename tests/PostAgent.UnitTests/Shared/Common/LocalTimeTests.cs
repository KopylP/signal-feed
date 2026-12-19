using PostAgent.Shared.Common;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Common;

public sealed class LocalTimeTests
{
    [Theory]
    [InlineData("Europe/Kyiv", "2026-11-24 10:00 (UTC+02:00)")]
    [InlineData("UTC", "2026-11-24 08:00 (UTC)")]
    [InlineData("Asia/Kolkata", "2026-11-24 13:30 (UTC+05:30)")]
    [InlineData("America/New_York", "2026-11-24 03:00 (UTC-05:00)")]
    public void StampWithOffset_ForZone_ShowsWallClockAndOffset(string id, string expected)
    {
        // Act
        var stamp = LocalTime.StampWithOffset(TestClock.Now, LocalTime.Zone(id));

        // Assert
        Assert.Equal(expected, stamp);
    }

    [Theory]
    [InlineData("Europe/Nowhere")]
    [InlineData("")]
    [InlineData(null)]
    public void Zone_WhenIdIsUnknown_FallsBackToUtc(string? id)
    {
        // Act
        var zone = LocalTime.Zone(id);

        // Assert
        Assert.Equal(TimeZoneInfo.Utc, zone);
    }

    [Fact]
    public void Offset_InSummer_FollowsDaylightSavingTime()
    {
        // Act
        var offset = LocalTime.Offset(new DateTimeOffset(2026, 7, 1, 8, 0, 0, TimeSpan.Zero), LocalTime.Zone("Europe/Kyiv"));

        // Assert
        Assert.Equal("UTC+03:00", offset);
    }
}
