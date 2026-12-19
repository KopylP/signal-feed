using PostAgent.Shared.Settings;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SourceRulesTests
{
    [Theory]
    [InlineData("@MyChannel", "mychannel")]
    [InlineData("t.me/mychannel", "mychannel")]
    [InlineData("HTTPS://T.ME/MyChannel", "mychannel")]
    [InlineData("https://t.me/my_channel/", "my_channel")]
    [InlineData("  some_group  ", "some_group")]
    public void TryParse_WhenUsernameIsTypedInKnownForm_ReturnsItNormalized(string typed, string expected)
    {
        // Act
        var username = SourceRules.TryParse(typed);

        // Assert
        Assert.Equal(expected, username);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("bad name")]
    [InlineData("імя_каналу")]
    [InlineData("a-b-c-d-e")]
    [InlineData("t.me/mychannel/123")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void TryParse_WhenTextIsNotTelegramUsername_ReturnsNull(string typed)
    {
        // Act
        var username = SourceRules.TryParse(typed);

        // Assert
        Assert.Null(username);
    }
}
