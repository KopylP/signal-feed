using PostAgent.Shared.Settings;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class ProposePromptResetToolTests
{
    [Fact]
    public async Task ProposePromptReset_WhenTextIsEditable_AddsResetToPlan()
    {
        // Arrange
        var (turn, tools) = new ChatToolServices().Turn();

        // Act
        await new ToolShim(tools).ProposePromptReset("profile", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([new SettingChange(SettingChangeKind.ResetPrompt, "profile")], turn.Plan.Changes);
    }
}
