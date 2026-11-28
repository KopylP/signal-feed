namespace PostAgent.Shared.Ai;

// The prompts as shipped. A prompt is its editable brief (<name>.md), then the shared profile where it uses one,
// then its fixed contract (<name>.contract.md): the contract comes last and says it wins, so no brief can override it.
public sealed class PromptLibrary
{
    public const string Profile = "profile";

    public static readonly IReadOnlyList<string> Names = ["scoring", "digest", "chat"];

    private static readonly HashSet<string> UsesProfile = ["scoring", "digest"];

    private static readonly Dictionary<string, string> Labels = new()
    {
        ["scoring"] = "оцінювання постів",
        ["digest"] = "дайджест",
        ["chat"] = "чат",
        [Profile] = "моя робота",
    };

    private readonly Dictionary<string, string> _contracts = Names.ToDictionary(n => n, n => Load(n + ".contract.md"));

    public PromptLibrary()
    {
        Editable = [.. Names.Append(Profile).Select(id => new EditablePrompt(id, Labels[id], Load(id + ".md")))];
    }

    public IReadOnlyList<EditablePrompt> Editable { get; }

    public EditablePrompt? Find(string id) => Editable.FirstOrDefault(e => e.Id == id.Trim().ToLowerInvariant());

    public bool Has(string name) => _contracts.ContainsKey(name);

    public string Contract(string name) => _contracts[name];

    // What is in force for an editable text: the owner's text, or the shipped default.
    public string Text(string id, IReadOnlyDictionary<string, string>? texts) =>
        texts is not null && texts.TryGetValue(id, out var own) ? own : Find(id)?.Default ?? string.Empty;

    // texts: the owner's texts by editable id; a missing id keeps the shipped default.
    public string Render(string name, IReadOnlyDictionary<string, string>? texts) =>
        string.Join("\n\n", Parts(name, texts).Select(p => p.Id == Profile ? "## My work\n" + p.Text : p.Text)) + "\n\n" + _contracts[name];

    // The prompt for the agent to read: the same text, with each editable part named and the fixed rules marked.
    public string Describe(string name, IReadOnlyDictionary<string, string>? texts) =>
        string.Concat(Parts(name, texts).Select(p => $"[editable text {p.Id}]\n{p.Text}\n[end of editable text {p.Id}]\n\n"))
        + "[fixed rules, not editable]\n" + _contracts[name];

    private IEnumerable<(string Id, string Text)> Parts(string name, IReadOnlyDictionary<string, string>? texts)
    {
        yield return (name, Text(name, texts).Trim());
        if (UsesProfile.Contains(name))
        {
            yield return (Profile, Text(Profile, texts).Trim());
        }
    }

    // Line endings are normalized: a checkout with CRLF must not stop a multi-line fragment from matching.
    private static string Load(string file) => Prompts.Load(file).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
}
