namespace PostAgent.Chat.Intake;

// What a message brings as an image: none, one the chat answers (Image), or one it refuses with a reply.
public sealed record AttachedImage(ImageStatus Status, QuestionImage? Image = null)
{
    public static readonly AttachedImage None = new(ImageStatus.None);
}
