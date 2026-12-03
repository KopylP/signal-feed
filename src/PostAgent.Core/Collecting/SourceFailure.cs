namespace PostAgent.Collecting;

// A source that could not be collected in this run, with the line the failure report shows for it.
public sealed record SourceFailure(string Username, string Line);
