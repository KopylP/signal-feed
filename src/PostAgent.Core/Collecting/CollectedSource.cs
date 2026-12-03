using PostAgent.Shared.Posts;

namespace PostAgent.Collecting;

// One source read in this run: its stored new posts and the cursor to move to once they are queued.
public sealed record CollectedSource(string Username, IReadOnlyList<PostRef> Posts, int LastPostId);
