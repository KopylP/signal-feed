using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;

namespace PostAgent.Collecting;

// Collects the sources of one run: reads (with the run's reader) and stores each source's new posts, then queues the posts of all
// sources at once for the embedding stage and only then moves the cursors.
public sealed class SourceCollector(
    IPostRepository posts,
    ISourceCursors cursors,
    [FromKeyedServices(StorageNames.DeduplicationQueue)] IPostQueue queue,
    SettingsEditor editor,
    ILogger<SourceCollector> log)
{
    public async Task<CollectedSource> CollectAsync(ISourceReader reader, string username, AgentOptions settings, CancellationToken ct)
    {
        var batch = await reader.ReadAsync(username, await cursors.GetLastPostIdAsync(username, ct), ct);
        var newPosts = PostBuilder.Build(batch.Source, batch.Messages, settings);

        foreach (var post in newPosts)
        {
            await posts.AddIfMissingAsync(post, ct);
        }

        await TryMarkVerifiedAsync(username, ct);

        log.LogInformation("@{Source} ({Type}): {Messages} messages, {Posts} posts",
            username, batch.Source.Type, batch.Messages.Count, newPosts.Count);
        return new CollectedSource(username, newPosts.Select(p => p.ToRef()).ToList(), batch.LastPostId);
    }

    // One queue write for the whole run: an hourly collection finds one to three posts per source, and batches cut per source would send
    // the fixed scoring prompt with every small batch. The order matters: posts and the queue first, the cursors last (AdvanceAsync).
    // If a run is cut off, the next one reads the same messages, and the embedding stage and the scorer skip the posts that are already done.
    public Task QueueAsync(IReadOnlyList<CollectedSource> collected, AgentOptions settings, CancellationToken ct) =>
        queue.EnqueueAsync(collected.SelectMany(c => c.Posts).ToList(), settings.ScoringBatchSize, ct);

    public Task AdvanceAsync(CollectedSource collected, CancellationToken ct) =>
        cursors.SetLastPostIdAsync(collected.Username, collected.LastPostId, ct);

    // A read that ended without an error confirms a source added from the bot. Never worth failing the collection for.
    private async Task TryMarkVerifiedAsync(string username, CancellationToken ct)
    {
        try
        {
            await editor.MarkSourceVerifiedAsync(username, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "@{Source} was read, but it could not be marked as verified", username);
        }
    }
}
