using PostAgent.Digest;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Digest;

public sealed class DigestPeriodTests
{
    // TestClock.Now (2026-11-24 08:00 UTC) is 10:00 in Kyiv (UTC+02:00).
    private static readonly TimeZoneInfo Kyiv = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv");
    private static readonly DateTimeOffset KyivMidnightToday = new(2026, 11, 23, 22, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset KyivMidnightYesterday = new(2026, 11, 22, 22, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Parse_WithoutArguments_ReturnsLastDay(string? text)
    {
        // Act
        var period = Parse(text);

        // Assert
        Assert.Equal((TestClock.Now.AddHours(-24), TestClock.Now), period);
    }

    [Theory]
    [InlineData("6", 6)]
    [InlineData("6h", 6)]
    [InlineData("12H", 12)]
    public void Parse_WhenTextIsNumber_ReturnsThatManyHoursBack(string text, int hours)
    {
        // Act
        var period = Parse(text);

        // Assert
        Assert.Equal((TestClock.Now.AddHours(-hours), TestClock.Now), period);
    }

    [Fact]
    public void Parse_WhenHoursExceedRetention_StopsAtRetention()
    {
        // Act
        var period = Parse("500", retentionDays: 2);

        // Assert
        Assert.Equal((TestClock.Now.AddDays(-2), TestClock.Now), period);
    }

    [Theory]
    [InlineData("today")]
    [InlineData("Сьогодні")]
    public void Parse_WhenTextIsToday_StartsAtReaderMidnight(string text)
    {
        // Act
        var period = Parse(text);

        // Assert
        Assert.Equal((KyivMidnightToday, TestClock.Now), period);
    }

    [Theory]
    [InlineData("yesterday")]
    [InlineData("вчора")]
    public void Parse_WhenTextIsYesterday_ReturnsWholePreviousReaderDay(string text)
    {
        // Act
        var period = Parse(text);

        // Assert
        Assert.Equal((KyivMidnightYesterday, KyivMidnightToday), period);
    }

    [Fact]
    public void Parse_WhenTextHasTwoTimes_ReturnsExactPeriodInReaderTimeZone()
    {
        // Act
        var period = Parse("2026-11-23T18:00 2026-11-23T23:00");

        // Assert
        Assert.Equal((new DateTimeOffset(2026, 11, 23, 16, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 11, 23, 21, 0, 0, TimeSpan.Zero)), period);
    }

    [Fact]
    public void Parse_WhenTextHasDatesOnly_ReturnsWholeDays()
    {
        // Act
        var period = Parse("2026-11-23 2026-11-23");

        // Assert
        Assert.Equal((KyivMidnightYesterday, KyivMidnightToday), period);
    }

    [Fact]
    public void Parse_WhenPeriodEndsInFuture_EndsAtNow()
    {
        // Act
        var period = Parse("2026-11-24T00:00 2026-12-31");

        // Assert
        Assert.Equal(TestClock.Now, period?.Until);
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("1 2 3")]
    [InlineData("2026-11-23T18:00 nonsense")]
    [InlineData("2026-10-01 2026-10-02")] // before the retention: nothing is stored
    public void Parse_WhenTextIsNotPeriod_ReturnsNull(string text)
    {
        // Act
        var period = Parse(text);

        // Assert
        Assert.Null(period);
    }

    private static (DateTimeOffset Since, DateTimeOffset Until)? Parse(string? text, int retentionDays = 3) =>
        DigestPeriod.Parse(text, TestClock.Now, Kyiv, retentionDays) is { } p ? (p.Since, p.Until) : null;
}
