using Microsoft.Extensions.AI;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Mocks;

public static class ChatClientMock
{
    // The model answers with the JSON in this test file (TestFiles/Responses/OpenAI).
    // finishReason Length: the answer was cut off at the output limit.
    public static void SetupAnswer(this Mock<IChatClient> chat, string responseFile, ChatFinishReason? finishReason = null) =>
        chat.Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, TestFiles.Read(responseFile))) { FinishReason = finishReason });

    // The messages and options of the one request the model got.
    public static (IReadOnlyList<ChatMessage> Messages, ChatOptions? Options) SingleRequest(this Mock<IChatClient> chat)
    {
        var request = Assert.Single(chat.Invocations, i => i.Method.Name == nameof(IChatClient.GetResponseAsync));
        return (((IEnumerable<ChatMessage>)request.Arguments[0]).ToList(), (ChatOptions?)request.Arguments[1]);
    }
}
