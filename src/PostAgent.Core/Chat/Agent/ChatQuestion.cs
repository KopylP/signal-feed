namespace PostAgent.Chat.Agent;

// One question of the reader as the agent takes it: the text, when they wrote it (metadata for the model), and the image it is about (ADR-0030).
public sealed record ChatQuestion(string Text, DateTimeOffset? SentAt = null, ChatImage? Image = null);
