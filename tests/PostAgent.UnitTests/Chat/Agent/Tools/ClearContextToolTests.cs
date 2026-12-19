using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class ClearContextToolTests
{
    [Fact]
    public async Task ClearContext_WhenCalled_MarksTurnWithoutPlanAndLeavesConversationToProcessor()
    {
        // Arrange
        var services = new ChatToolServices();
        var (turn, tools) = services.Turn();

        // Act
        var answer = await new ToolShim(tools).ClearContext(TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Done", answer);
        Assert.True(turn.ClearsContext);
        Assert.Empty(turn.Plan.Changes);
        Assert.Empty(services.Chats.Invocations); // ChatProcessor drops the session when it saves the answer
    }
}
