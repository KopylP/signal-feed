using PostAgent.Shared.Settings;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class RemoveWatchToolTests
{
    private readonly ChatToolServices _services = new();

    public RemoveWatchToolTests() => _services.SetupStored(SettingsOverrides.Empty with { Watches = ["google core update", "ai overviews"] });

    [Fact]
    public async Task RemoveWatch_WhenTopicIsFollowed_RemovesItAtOnce()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).RemoveWatch("AI Overviews", TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Done", answer);
        Assert.Empty(turn.Plan.Changes);
        Assert.Equal(["google core update"], Assert.Single(_services.Saved()).Watches);
    }

    [Fact]
    public async Task RemoveWatch_WhenTopicIsNotFollowed_SendsModelBackToList()
    {
        // Act
        var answer = await new ToolShim(_services.Turn().Tools).RemoveWatch("seo", TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("not followed", answer);
        _services.VerifyNothingSaved();
    }
}
