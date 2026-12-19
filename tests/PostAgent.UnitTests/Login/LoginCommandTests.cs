using PostAgent.Login;

namespace PostAgent.UnitTests.Login;

public sealed class LoginCommandTests
{
    [Theory]
    [InlineData("/login", true)]
    [InlineData(" /LOGIN ", true)]
    [InlineData("/login@signal_bot", true)]
    [InlineData("/login now", false)]
    [InlineData("/loginx", false)]
    [InlineData("login", false)]
    [InlineData(null, false)]
    public void Is_ForMessageText_RecognizesOnlyBareCommand(string? text, bool expected)
    {
        // Act
        var isLogin = LoginCommand.Is(text);

        // Assert
        Assert.Equal(expected, isLogin);
    }
}
