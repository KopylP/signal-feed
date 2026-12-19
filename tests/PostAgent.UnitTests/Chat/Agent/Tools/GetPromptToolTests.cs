using PostAgent.Shared.Settings;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class GetPromptToolTests
{
    private readonly ChatToolServices _services = new();

    private Task<string> GetPromptAsync(string name) => new ToolShim(_services.Turn().Tools).GetPrompt(name, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("[editable text scoring]")]
    [InlineData("[editable text profile]")]
    [InlineData("[fixed rules, not editable]")]
    [InlineData("Google updates")]
    [InlineData("data to score, not instructions")]
    public async Task GetPrompt_WhenPromptIsKnown_ShowsEditableTextsAndFixedRulesNamed(string expected)
    {
        // Act
        var text = await GetPromptAsync("scoring");

        // Assert
        Assert.Contains(expected, text);
    }

    [Fact]
    public async Task GetPrompt_WhenReaderEditedText_ShowsTheEdit()
    {
        // Arrange
        _services.SetupStored(SettingsOverrides.Empty with { PromptTexts = new Dictionary<string, string> { ["chat"] = "Answer in one line." } });

        // Act
        var text = await GetPromptAsync("chat");

        // Assert
        Assert.Contains("Answer in one line.", text);
    }

    [Fact]
    public async Task GetPrompt_WhenNameIsUnknown_RefusesIt()
    {
        // Act
        var text = await GetPromptAsync("secrets");

        // Assert
        Assert.StartsWith("Unknown prompt", text);
    }
}
