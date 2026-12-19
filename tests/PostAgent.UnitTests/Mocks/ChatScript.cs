using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace PostAgent.UnitTests.Mocks;

// A model that answers with scripted responses one by one (the last one repeats), with or without streaming, and records each request
// as it was at the time of the call (the function-calling layer keeps adding to the list it passes).
public sealed partial class ChatScript
{
    private readonly ChatResponse[] _script;
    private readonly string? _textWhenNoTools;

    private ChatScript(ChatResponse[] script, string? textWhenNoTools)
    {
        _script = script;
        _textWhenNoTools = textWhenNoTools;
    }

    public List<IReadOnlyList<ChatMessage>> Calls { get; } = [];

    public ChatOptions? LastOptions { get; private set; }

    // textWhenNoTools: what a real model does once the function-calling layer takes the tools away: it answers in text.
    public static ChatScript Setup(Mock<IChatClient> chat, ChatResponse[] script, string? textWhenNoTools = null)
    {
        var recorder = new ChatScript(script, textWhenNoTools);
        chat.Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<ChatMessage> messages, ChatOptions? options, CancellationToken _) => recorder.Next(messages, options));
        chat.Setup(c => c.GetStreamingResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions?>(), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<ChatMessage> messages, ChatOptions? options, CancellationToken _) => Stream(recorder.Next(messages, options)));
        return recorder;
    }

    private ChatResponse Next(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        Calls.Add(messages.ToList());
        LastOptions = options;
        return _textWhenNoTools is not null && options?.Tools is not { Count: > 0 }
            ? new ChatResponse(new ChatMessage(ChatRole.Assistant, _textWhenNoTools))
            : WithFreshCallIds(_script[Math.Min(Calls.Count - 1, _script.Length - 1)]);
    }

    // A repeated tool call is a new call each time, as with a real model: the same call id twice would be one call.
    private static ChatResponse WithFreshCallIds(ChatResponse response) =>
        new(response.Messages.Select(m => new ChatMessage(m.Role,
            m.Contents.Select(c => c is FunctionCallContent call ? new FunctionCallContent(Guid.NewGuid().ToString("N"), call.Name, call.Arguments) : c).ToList())).ToList());

    // Text in small chunks that keep every character, one message id per message, so that a test sees the text grow.
    private static async IAsyncEnumerable<ChatResponseUpdate> Stream(ChatResponse response, [EnumeratorCancellation] CancellationToken ct = default)
    {
        await Task.Yield();
        var n = 0;
        foreach (var message in response.Messages)
        {
            var id = "m" + n++;
            foreach (var content in message.Contents)
            {
                if (content is TextContent text)
                {
                    foreach (var chunk in Words().Matches(text.Text).Select(m => m.Value))
                    {
                        yield return new ChatResponseUpdate(message.Role, chunk) { MessageId = id };
                    }
                }
                else
                {
                    yield return new ChatResponseUpdate(message.Role, [content]) { MessageId = id };
                }
            }
        }
    }

    [GeneratedRegex(@"\S+\s*")]
    private static partial Regex Words();
}
