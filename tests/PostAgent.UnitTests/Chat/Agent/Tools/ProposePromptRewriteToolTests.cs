using PostAgent.Shared.Settings;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class ProposePromptRewriteToolTests
{
    private readonly ChatToolServices _services = new();

    [Fact]
    public async Task ProposePromptRewrite_WhenTextIsEditable_AddsWholeTextToPlanWithoutSaving()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ProposePromptRewrite("scoring", "1. Only Google updates.\n2. Link building.", TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("Nothing is changed yet", answer);
        Assert.Equal([new SettingChange(SettingChangeKind.RewritePrompt, "scoring", "1. Only Google updates.\n2. Link building.")], turn.Plan.Changes);
        _services.VerifyNothingSaved();
    }

    [Fact]
    public async Task ProposePromptRewrite_WhenPartIsFixed_RefusesIt()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ProposePromptRewrite("scoring-fields", "x", TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Unknown prompt", answer);
        Assert.Empty(turn.Plan.Changes);
    }
}
