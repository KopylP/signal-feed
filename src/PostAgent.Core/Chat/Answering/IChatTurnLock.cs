namespace PostAgent.Chat.Answering;

// One turn per chat at a time across all instances: two quick messages are answered one after the other, each on the conversation
// the previous one saved, so the model never runs twice for one message. Different chats never wait for each other.
public interface IChatTurnLock
{
    // Waits while another turn of the same chat holds it; disposing the handle releases it.
    Task<IAsyncDisposable> AcquireAsync(long chatId, CancellationToken ct);
}
