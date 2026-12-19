using PostAgent.Shared.Settings;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class ProposeRemoveSourceToolTests
{
    private readonly ChatToolServices _services = new();

    [Fact]
    public async Task ProposeRemoveSource_WhenSourceIsNotThere_AsksForList()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ProposeRemoveSource("nothere", TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("get_settings", answer);
        Assert.Empty(turn.Plan.Changes);
    }

    [Fact]
    public async Task ProposeRemoveSource_WhenItWouldRemoveLastSource_RejectsIt()
    {
        // Arrange
        var (turn, tools) = _services.Turn();
        var shim = new ToolShim(tools);
        await shim.ProposeRemoveSource("news", TestContext.Current.CancellationToken);

        // Act
        var answer = await shim.ProposeRemoveSource("chat", TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Rejected", answer);
        Assert.Equal([new SettingChange(SettingChangeKind.RemoveSource, "news")], turn.Plan.Changes);
    }
}
