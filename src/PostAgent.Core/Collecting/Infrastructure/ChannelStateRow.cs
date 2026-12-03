namespace PostAgent.Collecting.Infrastructure;

// One row per source in the ChannelState table (partition "source", row key the username), shared by SourceCursors, SourceThrottles
// and ChannelPeers so that forgetting a source forgets all of it. Every write merges, so no writer drops another one's columns.
public static class ChannelStateRow
{
    public const string Partition = "source";

    public const string LastPostId = "LastPostId";
    public const string ThrottledRuns = "ThrottledRuns";
    public const string ChannelId = "ChannelId";
    public const string ChannelAccessHash = "ChannelAccessHash";
}
