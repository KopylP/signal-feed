using PostAgent.Digest.Infrastructure;

namespace PostAgent.TestKit.Digest;

// The digest model's answer, as DigestSummarizer parses it.
public static class DigestSummaryFactory
{
    public static DigestSummary Create(
        string overview = "Головне",
        IReadOnlyList<HeadlineEntry>? headlines = null,
        IReadOnlyList<NoteEntry>? forMarketplace = null,
        IReadOnlyList<NotableEntry>? notable = null,
        IReadOnlyList<PickEntry>? recommended = null,
        IReadOnlyList<string>? needsVerification = null,
        string skipped = "") =>
        new(overview, [.. headlines ?? []], [.. forMarketplace ?? []], [.. notable ?? []], [.. recommended ?? []], [.. needsVerification ?? []], skipped);
}
