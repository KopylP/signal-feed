namespace PostAgent.Shared.Ai;

// The system prompt of a model call: the owner's brief (and profile) followed by the fixed contract.
public interface IPromptProvider
{
    // file is the name with the extension, like "scoring.md".
    Task<string> GetAsync(string file, CancellationToken ct);
}
