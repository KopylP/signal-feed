using PostAgent.Chat.Agent;
using PostAgent.Chat.Answering;
using PostAgent.Chat.Intake;

namespace PostAgent.Tests.Fakes;

// Returns a few bytes for every file id, or fails like an unreachable Bot API.
public sealed class FakeChatImages : IChatImages
{
    public bool Fail { get; init; }

    public List<QuestionImage> Downloaded { get; } = [];

    public Task<ChatImage> DownloadAsync(QuestionImage image, CancellationToken ct)
    {
        if (Fail)
        {
            throw new HttpRequestException("Bot API unreachable");
        }

        Downloaded.Add(image);
        return Task.FromResult(new ChatImage(BinaryData.FromString(image.FileId), image.MediaType));
    }
}
