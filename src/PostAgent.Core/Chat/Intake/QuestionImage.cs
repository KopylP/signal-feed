namespace PostAgent.Chat.Intake;

// The image a question is about, as it travels through the chat queue (ADR-0030): the Bot API file id and the media type the model is told.
// Never the file link, which carries the bot token, and never the bytes, which a queue message cannot hold.
public sealed record QuestionImage(string FileId, string MediaType);
