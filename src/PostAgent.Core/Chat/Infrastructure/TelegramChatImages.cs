using Microsoft.Extensions.Options;
using PostAgent.Chat.Agent;
using PostAgent.Chat.Answering;
using PostAgent.Chat.Intake;
using PostAgent.Shared.Settings;
using Telegram.Bot;

namespace PostAgent.Chat.Infrastructure;

// Fetches an image the reader sent through the Bot API (ADR-0030). The file link carries the bot token, so only the bytes leave this class.
public sealed class TelegramChatImages(HttpClient http, IOptions<AgentOptions> options) : IChatImages
{
    private readonly TelegramBotClient _bot = new(options.Value.TelegramBotToken, http);

    public async Task<ChatImage> DownloadAsync(QuestionImage image, CancellationToken ct)
    {
        var file = await _bot.GetFile(image.FileId, ct);

        // The webhook already refused a larger image; this only guards against a size Telegram did not report there.
        if (file.FileSize > ImageAttachment.MaxBytes)
        {
            throw new InvalidOperationException($"The image of {file.FileSize} bytes is over the chat limit.");
        }

        using var content = new MemoryStream();
        await _bot.DownloadFile(file, content, ct);
        return new ChatImage(BinaryData.FromBytes(content.ToArray()), image.MediaType);
    }
}
