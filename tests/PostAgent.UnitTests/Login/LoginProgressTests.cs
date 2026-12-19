using PostAgent.Login;

namespace PostAgent.UnitTests.Login;

public sealed class LoginProgressTests
{
    [Fact]
    public void CountFailure_OnThirdFailure_ReportsTriesUsedUp()
    {
        // Arrange
        var progress = new LoginProgress();
        progress.CountFailure();
        progress.CountFailure();

        // Act
        var usedUp = progress.CountFailure();

        // Assert
        Assert.True(usedUp);
    }

    [Fact]
    public void CountFailure_OnSecondFailure_LeavesOneTry()
    {
        // Arrange
        var progress = new LoginProgress();
        progress.CountFailure();

        // Act
        var usedUp = progress.CountFailure();

        // Assert
        Assert.False(usedUp);
    }
}
