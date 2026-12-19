using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Chat;
using PostAgent.Chat.Agent;
using PostAgent.Chat.Intake;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Notifications;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Chat;

public sealed class ChatFunctionTests
{
    private readonly Mock<IChatStateStore> _state = new();
    private readonly Mock<IChatAgent> _agent = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();
    private readonly ChatFunction _function;

    public ChatFunctionTests()
    {
        _state.SetupConversation(TestChats.Owner, ChatStateFactory.Conversation());
        _agent.SetupAnswer("відповідь");
        _function = new ChatFunction(ChatProcessorFactory.Create(_state.Object, _agent.Object, _notifier.Object), NullLogger<ChatFunction>.Instance);
    }

    [Fact]
    public async Task Run_WhenMessageIsValid_AnswersQuestion()
    {
        // Arrange
        var message = new ChatRequest(10, "питання", "r1", TestChats.Owner).ToMessage();

        // Act
        await _function.Run(message, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([(TestChats.Owner, "відповідь")], _notifier.Replies());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    public async Task Run_WhenMessageIsMalformed_DropsItWithoutThrowing(string message)
    {
        // Act
        await _function.Run(message, TestContext.Current.CancellationToken);

        // Assert
        _agent.VerifyNeverAsked();
        Assert.Empty(_notifier.Invocations);
    }
}
