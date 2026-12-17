using Telegram.Bot.Types;

namespace PostAgent.Chat.Intake;

// Picks the one image a question is about (ADR-0030): the photo or image file of the message, or else of the message it replies to.
// The webhook decides here what the chat function will serve, so nothing it would refuse is queued (ADR-0024).
public static class ImageAttachment
{
    // Bounds the download and the input tokens of one question; a photo Telegram compressed is far below it.
    public const long MaxBytes = 5 * 1024 * 1024;

    // Telegram re-encodes every photo as JPEG.
    private const string PhotoMediaType = "image/jpeg";

    // The formats the model reads; a GIF is left out because an animated one is refused.
    private static readonly string[] ImageFileTypes = ["image/jpeg", "image/png", "image/webp"];

    public static AttachedImage Of(Message message)
    {
        var own = Pick(message);
        if (own.Status != ImageStatus.None)
        {
            return own;
        }

        // The message replied to is only context for the reader's words: without words (a sticker) it is no question, and an image there
        // that cannot be served is left out, not refused.
        var words = message.Text ?? message.Caption;
        return !string.IsNullOrWhiteSpace(words) && message.ReplyToMessage is { } reply && Pick(reply) is { Status: ImageStatus.Attached } replied
            ? replied
            : AttachedImage.None;
    }

    private static AttachedImage Pick(Message message)
    {
        if (message.Photo is { Length: > 0 } sizes)
        {
            // Sizes come from the smallest to the largest; a size without a known length is taken as one that fits.
            var fitting = sizes.LastOrDefault(s => s.FileSize is null or <= MaxBytes);
            return fitting is null
                ? new AttachedImage(ImageStatus.TooLarge)
                : new AttachedImage(ImageStatus.Attached, new QuestionImage(fitting.FileId, PhotoMediaType));
        }

        if (message.Document is { MimeType: { } type } file && type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            if (!ImageFileTypes.Contains(type, StringComparer.OrdinalIgnoreCase))
            {
                return new AttachedImage(ImageStatus.Unsupported);
            }

            return file.FileSize > MaxBytes
                ? new AttachedImage(ImageStatus.TooLarge)
                : new AttachedImage(ImageStatus.Attached, new QuestionImage(file.FileId, type.ToLowerInvariant()));
        }

        return AttachedImage.None;
    }
}
