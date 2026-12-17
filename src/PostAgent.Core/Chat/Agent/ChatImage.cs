namespace PostAgent.Chat.Agent;

// The bytes of an image the reader sent, with the media type the model is told.
public sealed record ChatImage(BinaryData Data, string MediaType);
