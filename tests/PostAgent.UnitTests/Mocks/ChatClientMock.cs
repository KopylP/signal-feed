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

    // The model answers "ok", with this token usage (null: the response reports none).
    public static void SetupReply(this Mock<IChatClient> chat, UsageDetails? usage = null) =>
        chat.Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")) { Usage = usage });

    // The model streams these updates.
    public static void SetupStream(this Mock<IChatClient> chat, params ChatResponseUpdate[] updates) =>
        chat.Setup(c => c.GetStreamingResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions?>(), It.IsAny<CancellationToken>()))
            .Returns(() => updates.ToAsyncEnumerable());

    // An update that only reports the tokens used.
    public static ChatResponseUpdate UsageUpdate(long input, long output) =>
        new() { Contents = [new UsageContent(new UsageDetails { InputTokenCount = input, OutputTokenCount = output })] };

    // The options of every request the model got, streamed or not, in order.
    public static IReadOnlyList<ChatOptions?> RequestOptions(this Mock<IChatClient> chat) =>
        chat.Invocations
            .Where(i => i.Method.Name is nameof(IChatClient.GetResponseAsync) or nameof(IChatClient.GetStreamingResponseAsync))
            .Select(i => (ChatOptions?)i.Arguments[1])
            .ToList();

    // The messages and options of the one request the model got.
    public static (IReadOnlyList<ChatMessage> Messages, ChatOptions? Options) SingleRequest(this Mock<IChatClient> chat)
    {
        var request = Assert.Single(chat.Invocations, i => i.Method.Name == nameof(IChatClient.GetResponseAsync));
        return (((IEnumerable<ChatMessage>)request.Arguments[0]).ToList(), (ChatOptions?)request.Arguments[1]);
    }
}
