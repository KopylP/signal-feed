using PostAgent.Shared.Settings;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class ProposeAddSourceToolTests
{
    private readonly ChatToolServices _services = new();

    [Fact]
    public async Task ProposeAddSource_WhenNameIsALink_NormalizesIt()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        await new ToolShim(tools).ProposeAddSource("https://t.me/NewChannel", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([new SettingChange(SettingChangeKind.AddSource, "newchannel")], turn.Plan.Changes);
    }

    [Fact]
    public async Task ProposeAddSource_WhenNameIsInvalid_RefusesIt()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ProposeAddSource("a b", TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("not a valid", answer);
        Assert.Empty(turn.Plan.Changes);
    }
}
