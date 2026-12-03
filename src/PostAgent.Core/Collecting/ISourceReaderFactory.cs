namespace PostAgent.Collecting;

// Opens a reader for one collection run. The caller owns it and must dispose it while it holds the session lock:
// disposing disconnects the client and writes the session back, which must never race a sign-in.
public interface ISourceReaderFactory
{
    ISourceReader Open();
}
