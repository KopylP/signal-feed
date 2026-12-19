using PostAgent.Shared.Settings;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class ProposePromptEditToolTests
{
    private const string StyleLine = "Keep answers short: a few sentences, or a short list written as separate lines. Do not repeat the whole digest.";

    private readonly ChatToolServices _services = new();

    [Fact]
    public async Task ProposePromptEdit_WhenFragmentIsInText_AddsEditToPlanWithoutSaving()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ProposePromptEdit("chat", StyleLine, "Answer in one line.", TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("Nothing is changed yet", answer);
        Assert.Equal([new SettingChange(SettingChangeKind.EditPrompt, "chat", "Answer in one line.", StyleLine)], turn.Plan.Changes);
        _services.VerifyNothingSaved();
    }

    [Fact]
    public async Task ProposePromptEdit_WhenTextIsEditedTwice_KeepsBothEditsInOrder()
    {
        // Arrange
        var (turn, tools) = _services.Turn();
        var shim = new ToolShim(tools);
        await shim.ProposePromptEdit("chat", StyleLine, "Answer in one line.", TestContext.Current.CancellationToken);

        // Act
        await shim.ProposePromptEdit("chat", "one line", "two lines", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["Answer in one line.", "two lines"], turn.Plan.Changes.Select(c => c.Value));
    }

    [Theory]
    [InlineData("scoring.contract", "a", "Unknown prompt")] // a fixed part
    [InlineData("chat", "not in the text", "Rejected")]     // a fragment that is not there
    public async Task ProposePromptEdit_WhenPartIsFixedOrFragmentIsMissing_RejectsIt(string prompt, string oldText, string expected)
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ProposePromptEdit(prompt, oldText, "b", TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith(expected, answer);
        Assert.Empty(turn.Plan.Changes);
    }
}
