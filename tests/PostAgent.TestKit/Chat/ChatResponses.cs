using Microsoft.Extensions.AI;

namespace PostAgent.TestKit.Chat;

// What the chat model answers in a scripted turn.
public static class ChatResponses
{
    public static ChatResponse Reply(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    public static ChatResponse ToolCall(string name, params (string Name, object? Value)[] arguments) =>
        new(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent(Guid.NewGuid().ToString("N"), name, arguments.ToDictionary(a => a.Name, a => a.Value))]));
}
