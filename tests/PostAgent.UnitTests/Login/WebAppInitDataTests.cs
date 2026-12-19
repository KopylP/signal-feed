using PostAgent.Login;
using PostAgent.TestKit;
using PostAgent.TestKit.Login;
using static PostAgent.TestKit.Login.InitDataSigner;

namespace PostAgent.UnitTests.Login;

public sealed class WebAppInitDataTests
{
    private static readonly DateTimeOffset Now = TestClock.Now;
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(10);

    [Fact]
    public void TryGetUserId_WhenSignedWithBotToken_ReturnsUser()
    {
        // Act
        var userId = WebAppInitData.TryGetUserId(Sign(42, Now.AddMinutes(-1)), BotToken, Now, MaxAge);

        // Assert
        Assert.Equal(42L, userId);
    }

    [Fact]
    public void TryGetUserId_WhenSignedWithAnotherBotToken_ReturnsNull()
    {
        // Act
        var userId = WebAppInitData.TryGetUserId(Sign(42, Now, "999:other"), BotToken, Now, MaxAge);

        // Assert
        Assert.Null(userId);
    }

    [Fact]
    public void TryGetUserId_WhenUserWasChangedAfterSigning_ReturnsNull()
    {
        // Arrange
        var tampered = Sign(42, Now).Replace("%22id%22%3A42", "%22id%22%3A43", StringComparison.Ordinal);

        // Act
        var userId = WebAppInitData.TryGetUserId(tampered, BotToken, Now, MaxAge);

        // Assert
        Assert.Null(userId);
    }

    [Theory]
    [InlineData(-11)]
    [InlineData(5)]
    public void TryGetUserId_WhenSignedOutsideMaxAgeOrInFuture_ReturnsNull(int minutesFromNow)
    {
        // Act
        var userId = WebAppInitData.TryGetUserId(Sign(42, Now.AddMinutes(minutesFromNow)), BotToken, Now, MaxAge);

        // Assert
        Assert.Null(userId);
    }

    [Fact]
    public void TryGetUserId_WhenFieldIsRepeated_ReturnsNull()
    {
        // Act
        var userId = WebAppInitData.TryGetUserId(Sign(42, Now) + "&auth_date=1", BotToken, Now, MaxAge);

        // Assert
        Assert.Null(userId);
    }

    [Fact]
    public void TryGetUserId_WhenUnknownFieldIsSigned_AcceptsIt()
    {
        // Act
        var userId = WebAppInitData.TryGetUserId(Sign(42, Now, extra: new() { ["signature"] = "abc" }), BotToken, Now, MaxAge);

        // Assert
        Assert.Equal(42L, userId);
    }

    [Fact]
    public void TryGetUserId_WhenUnknownFieldWasChanged_ReturnsNull()
    {
        // Arrange
        var data = Sign(42, Now, extra: new() { ["signature"] = "abc" }).Replace("signature=abc", "signature=abd", StringComparison.Ordinal);

        // Act
        var userId = WebAppInitData.TryGetUserId(data, BotToken, Now, MaxAge);

        // Assert
        Assert.Null(userId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("auth_date=1")]
    [InlineData("hash=zz")]
    [InlineData("user=%7B%7D&auth_date=1&hash=0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("garbage")]
    public void TryGetUserId_WhenDataIsMalformed_ReturnsNull(string data)
    {
        // Act
        var userId = WebAppInitData.TryGetUserId(data, BotToken, Now, MaxAge);

        // Assert
        Assert.Null(userId);
    }

    [Fact]
    public void TryGetUserId_WithoutBotToken_ReturnsNull()
    {
        // Act
        var userId = WebAppInitData.TryGetUserId(Sign(42, Now, ""), "", Now, MaxAge);

        // Assert
        Assert.Null(userId);
    }
}
