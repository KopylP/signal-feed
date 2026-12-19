using PostAgent.Pairing;

namespace PostAgent.UnitTests.Pairing;

public sealed class StartCommandTests
{
    [Theory]
    [InlineData("/start abc123", "abc123")]
    [InlineData("  /start   abc123  ", "abc123")]
    [InlineData("/start@signal_feed_bot abc123", "abc123")]
    public void ParseKey_WhenStartHasKey_ReturnsKey(string text, string expected)
    {
        // Act
        var key = StartCommand.ParseKey(text);

        // Assert
        Assert.Equal(expected, key);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/start")]
    [InlineData("hello abc123")]
    [InlineData("/starting abc123")]
    [InlineData("abc123")]
    public void ParseKey_WhenTextIsNotStartWithKey_ReturnsNull(string? text)
    {
        // Act
        var key = StartCommand.ParseKey(text);

        // Assert
        Assert.Null(key);
    }

    [Theory]
    [InlineData("/start", true)]
    [InlineData("/start abc123", true)]
    [InlineData("  /start   abc123  ", true)]
    [InlineData("/start@signal_feed_bot", true)]
    [InlineData("/START abc123", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("hello", false)]
    [InlineData("/starting", false)]
    [InlineData("/help", false)]
    [InlineData("please /start", false)]
    public void IsStart_ForText_RecognizesStartWithOrWithoutKey(string? text, bool expected)
    {
        // Act
        var isStart = StartCommand.IsStart(text);

        // Assert
        Assert.Equal(expected, isStart);
    }
}
