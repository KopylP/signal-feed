using PostAgent.Shared.Settings;

namespace PostAgent.Collecting;

// How far back one read of a source goes. A new source starts FirstRunLookbackHours back (min_id 0 would be its whole history).
// A known source reads the gap after an outage only as far as RetentionDays: older posts would be embedded and scored, then deleted
// by the next cleanup without ever reaching a digest.
public static class ReadWindow
{
    public static DateTimeOffset Start(int lastPostId, DateTimeOffset now, AgentOptions options) =>
        lastPostId == 0 ? now.AddHours(-options.FirstRunLookbackHours) : now.AddDays(-options.RetentionDays);
}
