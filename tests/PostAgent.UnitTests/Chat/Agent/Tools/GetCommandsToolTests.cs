using PostAgent.Shared.Chat;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class GetCommandsToolTests
{
    [Fact]
    public async Task GetCommands_WhenCalled_ListsEveryCommandAndWhatCanBeAskedDirectly()
    {
        // Act
        var result = await new ToolShim(new ChatToolServices().Turn().Tools).GetCommands(TestContext.Current.CancellationToken);

        // Assert
        Assert.All(BotCommands.All, c => Assert.Contains(c.Usage, result));
        Assert.Contains("оцінити новину", result);
        Assert.DoesNotContain("кнопки 👍/👎", result);
    }
}
