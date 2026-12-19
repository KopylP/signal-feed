using PostAgent.Shared.Settings;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class GetSettingsToolTests
{
    private readonly ChatToolServices _services = new();

    private Task<string> GetSettingsAsync() => new ToolShim(_services.Turn().Tools).GetSettings(TestContext.Current.CancellationToken);

    [Fact]
    public async Task GetSettings_WhenCalled_ShowsValuesAndSourcesButNoSecret()
    {
        // Act
        var text = await GetSettingsAsync();

        // Assert
        Assert.Contains("DigestSize", text);
        Assert.Contains("OpenAIChatModel", text);
        Assert.Contains("@news (alerts", text);
        Assert.DoesNotContain("sk-test", text);
    }

    [Fact]
    public async Task GetSettings_WhenTopicIsFollowed_ShowsIt()
    {
        // Arrange
        _services.SetupStored(SettingsOverrides.Empty with { Watches = ["Google core update"] });

        // Act
        var text = await GetSettingsAsync();

        // Assert
        Assert.Contains("Google core update", text);
    }
}
