using PostAgent.Digest;

namespace PostAgent.TestKit.Digest;

public static class DigestReportFactory
{
    public static DigestReport Create(
        string? overview = "Огляд дня",
        IReadOnlyList<DigestEntry>? headlines = null,
        IReadOnlyList<DigestEntry>? forMarketplace = null,
        IReadOnlyList<DigestEntry>? notable = null,
        IReadOnlyList<DigestEntry>? recommended = null,
        IReadOnlyList<string>? needsVerification = null,
        DigestSkipped? skipped = null) =>
        new(overview, headlines ?? [], forMarketplace ?? [], notable ?? [], recommended ?? [], needsVerification ?? [], skipped ?? DigestSkipped.None);
}
