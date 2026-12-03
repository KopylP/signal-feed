namespace PostAgent.Collecting;

// How many collections in a row Telegram throttled a source. One throttled run is routine, but a long FLOOD_WAIT stops a source for
// hours, and without a report that looks like a quiet channel. The count starts again when the source is collected (its cursor moves).
public interface ISourceThrottles
{
    // Counts one more throttled run of the source and returns how many there are in a row now.
    Task<int> RecordAsync(string username, CancellationToken ct);
}
