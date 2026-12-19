using PostAgent.Chat.Agent;
using PostAgent.Shared.Chat;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Mocks;

public static class ChatAgentMock
{
    public static void SetupAnswer(this Mock<IChatAgent> agent, string text) => agent.SetupReply(new ChatReply(text, ChatStateFactory.Session()));

    public static void SetupReply(this Mock<IChatAgent> agent, ChatReply reply) =>
        agent.Setup(a => a.AskAsync(It.IsAny<long>(), It.IsAny<ChatState>(), It.IsAny<ChatQuestion>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(reply);

    public static void SetupFailure(this Mock<IChatAgent> agent, Exception failure) =>
        agent.Setup(a => a.AskAsync(It.IsAny<long>(), It.IsAny<ChatState>(), It.IsAny<ChatQuestion>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

    // The questions asked, in order.
    public static IReadOnlyList<ChatQuestion> Questions(this Mock<IChatAgent> agent) =>
        agent.Invocations
            .Where(i => i.Method.Name == nameof(IChatAgent.AskAsync))
            .Select(i => i.Argument<ChatQuestion>(2))
            .ToList();

    public static void VerifyNeverAsked(this Mock<IChatAgent> agent) =>
        agent.Verify(a => a.AskAsync(It.IsAny<long>(), It.IsAny<ChatState>(), It.IsAny<ChatQuestion>(), It.IsAny<CancellationToken>()), Times.Never);
}
