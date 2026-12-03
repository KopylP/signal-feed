using PostAgent.Shared.Notifications;
using PostAgent.Shared.Posts;

namespace PostAgent.Alerts;

// Sends a decided alert once: a Telegram send is never retried, because a timed-out send may still have been delivered.
// A failed alert is dropped; its posts stay unsent, so the digest still shows them.
public sealed class AlertSender(IPostRepository posts, ITelegramNotifier notifier, ILogger<AlertSender> log)
{
    public async Task SendAsync(AlertRequest request, CancellationToken ct)
    {
        var hits = await LoadUnsentAsync(request, ct);
        if (hits.Count == 0)
        {
            log.LogWarning("The posts of an alert are gone or already sent, nothing to send: {Kind}", request.Kind);
            return;
        }

        if (await TryDeliverAsync(request.Kind, hits, ct))
        {
            await TryMarkSentAsync(hits.Select(h => h.Post), ct);
        }
    }

    // The posts as they are now, without those already sent: a safety net for a message delivered twice by the queue.
    private async Task<IReadOnlyList<WatchHit>> LoadUnsentAsync(AlertRequest request, CancellationToken ct)
    {
        var stored = (await posts.GetAsync(request.Posts.Select(p => new PostRef(p.PartitionKey, p.RowKey)), ct)).ToDictionary(p => p.ToRef());

        return request.Posts
            .Select(p => stored.GetValueOrDefault(new PostRef(p.PartitionKey, p.RowKey)) is { Status: not PostStatus.Sent } post
                ? new WatchHit(post, p.Topic ?? string.Empty)
                : null)
            .OfType<WatchHit>()
            .ToList();
    }

    private async Task<bool> TryDeliverAsync(AlertKind kind, IReadOnlyList<WatchHit> hits, CancellationToken ct)
    {
        var text = kind == AlertKind.Group ? AlertMessage.Format(hits.Select(h => h.Post).ToList()) : WatchAlertMessage.Format(hits);
        try
        {
            await notifier.SendAsync(text, ct);
            log.LogInformation("Alert sent: {Kind}, {Count} posts", kind, hits.Count);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "An alert could not be sent and was dropped: {Kind}, {Count} posts", kind, hits.Count);
            return false;
        }
    }

    // The alert is delivered, so a failure here must not fail the message: the queue would send the alert again.
    private async Task TryMarkSentAsync(IEnumerable<PostEntity> sent, CancellationToken ct)
    {
        try
        {
            await posts.MarkSentAsync(sent, alertedAt: null, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "An alert was sent but its posts could not be marked sent; the digest may repeat them");
        }
    }
}
