using Microsoft.Extensions.AI;

namespace PostAgent.Chat.Agent;

// An image lives for the turn it came with (ADR-0030): kept in the conversation it would grow the blob and be paid for on every later question.
// The marker tells the model that there was an image; its own answer is what the conversation remembers of it.
public static class ImageHistory
{
    public const string Marker = "[The reader attached an image here; it was shown for that turn only and is no longer available.]";

    public static List<ChatMessage> WithoutImages(IEnumerable<ChatMessage> messages) =>
        messages.Select(WithoutImages).ToList();

    private static ChatMessage WithoutImages(ChatMessage message)
    {
        if (!message.Contents.OfType<DataContent>().Any())
        {
            return message;
        }

        var copy = message.Clone();
        copy.Contents = message.Contents.Select(c => c is DataContent ? new TextContent("\n" + Marker) : c).ToList();
        return copy;
    }
}
