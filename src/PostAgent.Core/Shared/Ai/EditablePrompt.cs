namespace PostAgent.Shared.Ai;

// A text the owner may change from the bot as a whole: the brief of a prompt, or the profile that several prompts share.
// Id is the key of the owner's stored text; Label is how the bot names it in Ukrainian.
public sealed record EditablePrompt(string Id, string Label, string Default);
