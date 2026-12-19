using PostAgent.Login;
using PostAgent.Shared.Notifications;

namespace PostAgent.UnitTests.Login;

public sealed class LoginButtonsTests
{
    private static string? WebApp(InlineKeyboard keyboard) => Assert.Single(Assert.Single(keyboard.Rows)).WebApp?.AbsoluteUri;

    [Fact]
    public void Build_WithValidHost_OpensFormForEachStagesOwnField()
    {
        // Act
        var buttons = LoginButtons.Build("agent.example.net", "attempt-1");

        // Assert
        Assert.NotNull(buttons);
        Assert.EndsWith("s=phone", WebApp(buttons.Phone), StringComparison.Ordinal);
        Assert.EndsWith("s=code", WebApp(buttons.Code), StringComparison.Ordinal);
        Assert.EndsWith("s=password", WebApp(buttons.Password), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("host/path")]
    public void Build_WithoutValidHost_ReturnsNull(string? host)
    {
        // Act
        var buttons = LoginButtons.Build(host, "attempt-1");

        // Assert
        Assert.Null(buttons);
    }
}
