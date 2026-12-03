using PostAgent.Shared.Chat;
using PostAgent.Shared.Common;
using PostAgent.Shared.Jobs;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Queues;
using PostAgent.Shared.Settings;

namespace PostAgent.Digest;

public sealed class DigestJob(
    IPostRepository posts,
    IDigestSummarizer summarizer,
    ITelegramNotifier notifier,
    IChatStateStore chatState,
    ChatResolver chats,
    IEffectiveOptions options,
    IPoisonQueues poisonQueues,
    TimeProvider time,
    ILogger<DigestJob> log) : IJob
{
    public string Name => "digest";

    public async Task RunAsync(CancellationToken ct)
    {
        await SendDigestAsync(ct);
        // The digest is the one message the owner reads every day; without this a message that failed five times would sit unnoticed.
        await WarnAboutPoisonQueuesAsync(ct);
    }

    // Runs again on failure (DigestFunction's retry) only while nothing was delivered: once the first message went out,
    // every later step is best-effort, because a retry would send the digest twice.
    private async Task SendDigestAsync(CancellationToken ct)
    {
        var settings = await options.GetAsync(ct);
        var now = time.GetUtcNow();

        var recent = await posts.GetSinceAsync(DigestSelector.QueryStart(now), now, PostFields.WithoutEmbedding, ct);
        var items = DigestSelector.Build(recent, settings, now);
        var unscored = DigestSelector.CountUnscored(recent, now);
        if (items.Count == 0)
        {
            await notifier.SendAsync(unscored > 0 ? DigestMessage.Unscored(unscored) : DigestMessage.NoPosts, ct);
            return;
        }

        var report = (await SummarizeAsync(items, ct)).WithSkipped(DigestSelector.CountSkipped(recent, items, now));
        await DeliverAsync(DigestMessage.Format(report, LocalTime.Zone(settings.TimeZone)), ct);
        log.LogInformation("Digest sent: {Count} posts", items.Count);

        await TryMarkSentAsync(items, ct);
        await StartConversationAsync(report, now, ct);
        if (unscored > 0)
        {
            log.LogWarning("{Count} posts were left unscored", unscored);
            await TrySendWarningAsync(DigestMessage.Unscored(unscored), ct);
        }
    }

    // The first message decides whether the digest went out: if it reached no chat, it throws and the run is retried.
    // After it, a failed part is logged and skipped, never repeated.
    private async Task DeliverAsync(IReadOnlyList<string> messages, CancellationToken ct)
    {
        await notifier.SendAsync(messages[0], ct);
        for (var part = 1; part < messages.Count; part++)
        {
            try
            {
                await notifier.SendAsync(messages[part], ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Part {Part} of {Parts} of the digest could not be sent", part + 1, messages.Count);
            }
        }
    }

    // A failed mark lets the next digest show the posts again: a repeat is better than failing a delivered digest.
    private async Task TryMarkSentAsync(IReadOnlyList<DigestItem> items, CancellationToken ct)
    {
        try
        {
            await posts.MarkSentAsync(items.Select(i => i.Post), alertedAt: null, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Digest sent, but its posts could not be marked sent; the next digest may repeat them");
        }
    }

    // Best-effort, so the run never fails after the digest went out.
    private async Task WarnAboutPoisonQueuesAsync(CancellationToken ct)
    {
        try
        {
            if (await poisonQueues.CountAsync(ct) is { Count: > 0 } counts)
            {
                log.LogWarning("Poison queues hold messages: {Queues}", string.Join(", ", counts.Select(c => $"{c.Queue}={c.Messages}")));
                await notifier.SendAsync(DigestMessage.PoisonQueues(counts), ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "The poison queues could not be checked");
        }
    }

    private async Task TrySendWarningAsync(string text, CancellationToken ct)
    {
        try
        {
            await notifier.SendAsync(text, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "A warning after the digest could not be sent");
        }
    }

    // Best-effort: the chat simply keeps the previous conversation.
    private async Task StartConversationAsync(DigestReport report, DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            var snapshot = report.ToSnapshot(now);
            foreach (var chatId in await chats.GetChatIdsAsync(ct))
            {
                await chatState.StartNewAsync(chatId, snapshot, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Digest sent, but the chat could not be told about it");
        }
    }

    private async Task<DigestReport> SummarizeAsync(IReadOnlyList<DigestItem> items, CancellationToken ct)
    {
        try
        {
            return await summarizer.SummarizeAsync(items, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Digest summary failed, sending the digest without it");
            return DigestReport.Plain(items);
        }
    }
}
