using System.Text.Json;
using PostAgent.Chat.Agent;
using PostAgent.Shared.Chat;

namespace PostAgent.Tests.Fakes;

internal sealed class FakeChatAgent(Func<ChatState, string, Task<ChatReply>> ask) : IChatAgent
{
    public FakeChatAgent(Func<string, string> answer)
        : this((_, text) => Task.FromResult(new ChatReply(answer(text), Session())))
    {
    }

    public int Calls { get; private set; }

    public static JsonElement Session() => JsonDocument.Parse("{}").RootElement.Clone();

    public long? LastChatId { get; private set; }

    public DateTimeOffset? LastSentAt => LastQuestion?.SentAt;

    public ChatQuestion? LastQuestion { get; private set; }

    public Task<ChatReply> AskAsync(long chatId, ChatState state, ChatQuestion question, CancellationToken ct)
    {
        Calls++;
        LastChatId = chatId;
        LastQuestion = question;
        return ask(state, question.Text);
    }
}
