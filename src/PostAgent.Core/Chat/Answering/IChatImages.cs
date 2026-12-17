using PostAgent.Chat.Agent;
using PostAgent.Chat.Intake;

namespace PostAgent.Chat.Answering;

public interface IChatImages
{
    // Throws when the file cannot be fetched; the caller tells the reader.
    Task<ChatImage> DownloadAsync(QuestionImage image, CancellationToken ct);
}
