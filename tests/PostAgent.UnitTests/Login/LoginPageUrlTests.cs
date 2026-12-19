using PostAgent.Login;

namespace PostAgent.UnitTests.Login;

public sealed class LoginPageUrlTests
{
    [Fact]
    public void Build_WithPlainHost_PointsAtFunctionAppPageOverHttps()
    {
        // Act
        var url = LoginPageUrl.Build("func-signal.azurewebsites.net", "a-b_c", LoginPageUrl.CodeStage);

        // Assert
        Assert.Equal("https://func-signal.azurewebsites.net/api/telegram/login?a=a-b_c&s=code", url?.AbsoluteUri);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("evil.example/path")]
    public void Build_WithoutPlainHost_ReturnsNull(string? host)
    {
        // Act
        var url = LoginPageUrl.Build(host, "id", LoginPageUrl.PhoneStage);

        // Assert
        Assert.Null(url);
    }
}
