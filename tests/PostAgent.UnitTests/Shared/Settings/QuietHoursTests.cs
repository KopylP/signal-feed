using PostAgent.Shared.Settings;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class QuietHoursTests
{
    private const string Kyiv = "Europe/Kyiv";

    // On 24 November Kyiv lives on UTC+2.
    private static DateTimeOffset Utc(int hour, int minute = 0) => new(2026, 11, 24, hour, minute, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void IsQuiet_WhenSettingIsEmpty_ReturnsFalse(string spec)
    {
        // Act
        var quiet = QuietHours.IsQuiet(spec, Kyiv, Utc(2));

        // Assert
        Assert.False(quiet);
    }

    [Theory]
    [InlineData(21, 0, true)]   // 23:00 in Kyiv
    [InlineData(23, 30, true)]  // 01:30
    [InlineData(4, 59, true)]   // 06:59
    [InlineData(5, 0, false)]   // 07:00, the end of the interval is not included
    [InlineData(12, 0, false)]
    [InlineData(20, 59, false)] // 22:59
    public void IsQuiet_WhenIntervalCrossesMidnight_IncludesStartAndExcludesEnd(int utcHour, int utcMinute, bool expected)
    {
        // Act
        var quiet = QuietHours.IsQuiet("23:00-07:00", Kyiv, Utc(utcHour, utcMinute));

        // Assert
        Assert.Equal(expected, quiet);
    }

    [Theory]
    [InlineData(8, true)]   // 10:00
    [InlineData(10, false)] // 12:00
    public void IsQuiet_WhenIntervalIsWithinDay_ReturnsWhetherTimeIsInside(int utcHour, bool expected)
    {
        // Act
        var quiet = QuietHours.IsQuiet("09:00-11:00", Kyiv, Utc(utcHour));

        // Assert
        Assert.Equal(expected, quiet);
    }

    [Theory]
    [InlineData(19, 59, false)] // 22:59 in summer time (UTC+3)
    [InlineData(20, 0, true)]   // 23:00
    [InlineData(3, 59, true)]   // 06:59
    [InlineData(4, 0, false)]   // 07:00
    public void IsQuiet_WhenDateIsInSummerTime_UsesZoneOffsetOfThatDate(int utcHour, int utcMinute, bool expected)
    {
        // Arrange
        var summerDay = new DateTimeOffset(2026, 7, 15, utcHour, utcMinute, 0, TimeSpan.Zero);

        // Act
        var quiet = QuietHours.IsQuiet("23:00-07:00", Kyiv, summerDay);

        // Assert
        Assert.Equal(expected, quiet);
    }

    [Fact]
    public void IsQuiet_WhenSettingIsMalformed_Throws()
    {
        // Act
        void Act() => QuietHours.IsQuiet("night", Kyiv, Utc(1));

        // Assert
        Assert.Throws<FormatException>(Act);
    }

    [Theory]
    [InlineData("")]
    [InlineData("23:00-07:00")]
    public void Validate_WhenSettingIsEmptyOrCorrect_ReturnsNull(string spec)
    {
        // Act
        var error = QuietHours.Validate(spec, Kyiv);

        // Assert
        Assert.Null(error);
    }

    [Theory]
    [InlineData("night", Kyiv)]
    [InlineData("23-07-01", Kyiv)]
    [InlineData("23:00-07:00", "Europe/Nowhere")]
    public void Validate_WhenSettingOrZoneIsWrong_DescribesIt(string spec, string zone)
    {
        // Act
        var error = QuietHours.Validate(spec, zone);

        // Assert
        Assert.NotNull(error);
    }
}
