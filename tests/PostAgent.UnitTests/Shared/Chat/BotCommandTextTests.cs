using PostAgent.Shared.Chat;

namespace PostAgent.UnitTests.Shared.Chat;

public sealed class BotCommandTextTests
{
    [Theory]
    [InlineData("/stats", "/stats", "")]
    [InlineData("  /stats   30  ", "/stats", "30")]
    [InlineData("/STATS 30", "/stats", "30")]
    [InlineData("/digest@signal_feed_bot today", "/digest", "today")]
    [InlineData("/digest 2026-11-25T18:00 2026-11-25T23:00", "/digest", "2026-11-25T18:00 2026-11-25T23:00")]
    [InlineData("/start\tKey", "/start", "Key")]
    public void Parse_WhenTextIsCommand_SplitsLowerCaseNameFromArguments(string text, string name, string arguments)
    {
        // Act
        var command = BotCommandText.Parse(text);

        // Assert
        Assert.Equal(new BotCommandText(name, arguments), command);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("hello /stats")]
    [InlineData("stats")]
    public void Parse_WhenTextDoesNotStartWithSlash_ReturnsNull(string? text)
    {
        // Act
        var command = BotCommandText.Parse(text);

        // Assert
        Assert.Null(command);
    }
}
