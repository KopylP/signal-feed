using PostAgent.Shared.Common;
using PostAgent.Shared.Jobs;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.Shared.TelegramSession;

namespace PostAgent.Collecting;

public sealed class CollectorJob(
    ISourceReaderFactory readers,
    SourceCollector collector,
    ISessionLock sessionLock,
    ITelegramNotifier notifier,
    IEffectiveOptions options,
    SettingsEditor editor,
    ISourceCursors cursors,
    ISourceThrottles throttles,
    TimeProvider time,
    ILogger<CollectorJob> log) : IJob
{
    private const int MinPauseMs = 1000;
    private const int MaxPauseMs = 2000;
    private const int MaxErrorChars = 150;

    // About three hours at the hourly schedule: long enough to skip the routine short waits, short enough to explain a silent day.
    public const int ReportAfterThrottledRuns = 3;

    public string Name => "collect";

    public async Task RunAsync(CancellationToken ct)
    {
        await using var held = await sessionLock.TryAcquireAsync(ct);
        if (held is null)
        {
            log.LogWarning("Collection skipped: another collection or a sign-in is using the Telegram session");
            return;
        }

        var settings = await options.GetAsync(ct);
        await TryForgetRemovedSourcesAsync(settings, ct);

        var (collected, readFailures) = await ReadSourcesAsync(settings, ct);
        var failures = readFailures.Concat(await QueueAndAdvanceAsync(collected, settings, ct)).ToList();

        // Without this report a failure (for example an expired session) would look like a quiet day.
        if (failures.Count > 0)
        {
            var unverified = await TryGetUnverifiedAsync(ct);
            await notifier.SendAsync(
                CollectionFailureMessage.Format(failures.Select(f => f.Line).ToList()),
                CollectionFailureMessage.RemovalKeyboard(failures.Select(f => f.Username).Where(unverified.Contains)),
                ct);
        }
    }

    // The reader lives only for the reads, inside the session lock: by the time the lock is released, the client is disconnected
    // and the session written back, so a sign-in that takes the lock next never shares the session with a live connection.
    private async Task<(IReadOnlyList<CollectedSource> Collected, IReadOnlyList<SourceFailure> Failures)> ReadSourcesAsync(
        AgentOptions settings, CancellationToken ct)
    {
        using var reader = readers.Open();
        var collected = new List<CollectedSource>();
        var failures = new List<SourceFailure>();
        foreach (var (index, username) in settings.SourceList.Index())
        {
            if (index > 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(MinPauseMs, MaxPauseMs)), time, ct); // do not overload Telegram
            }

            var (source, failure) = await TryCollectAsync(reader, username, settings, ct);
            if (source is not null)
            {
                collected.Add(source);
            }
            else if (failure is not null)
            {
                failures.Add(failure);
            }
        }

        return (collected, failures);
    }

    private async Task<(CollectedSource? Source, SourceFailure? Failure)> TryCollectAsync(ISourceReader reader, string username, AgentOptions settings, CancellationToken ct)
    {
        try
        {
            return (await collector.CollectAsync(reader, username, settings, ct), null);
        }
        catch (SourceThrottledException ex)
        {
            log.LogWarning("@{Source} skipped until the next run: {Message}", username, ex.Message);
            return (null, await CountThrottledRunAsync(username, ex, ct));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Collecting @{Source} failed", username);
            return (null, Failure(username, ex));
        }
    }

    // A throttled run is an expected temporary skip, not a failure: it is reported once, when it happened ReportAfterThrottledRuns times in a row.
    private async Task<SourceFailure?> CountThrottledRunAsync(string username, SourceThrottledException ex, CancellationToken ct)
    {
        try
        {
            return await throttles.RecordAsync(username, ct) == ReportAfterThrottledRuns
                ? new SourceFailure(username, CollectionFailureMessage.ThrottledLine(username, ex.Message, ReportAfterThrottledRuns))
                : null;
        }
        catch (Exception countFailure) when (countFailure is not OperationCanceledException)
        {
            log.LogWarning(countFailure, "The throttled runs of @{Source} could not be counted", username);
            return null;
        }
    }

    // A failed queue write leaves every cursor where it was, so the next run reads the same messages again.
    private async Task<IReadOnlyList<SourceFailure>> QueueAndAdvanceAsync(
        IReadOnlyList<CollectedSource> collected, AgentOptions settings, CancellationToken ct)
    {
        try
        {
            await collector.QueueAsync(collected, settings, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Queueing the posts of {Count} sources failed", collected.Count);
            return collected.Select(c => Failure(c.Username, ex)).ToList();
        }

        var failures = new List<SourceFailure>();
        foreach (var source in collected)
        {
            try
            {
                await collector.AdvanceAsync(source, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "The cursor of @{Source} could not be moved", source.Username);
                failures.Add(Failure(source.Username, ex));
            }
        }

        return failures;
    }

    private static SourceFailure Failure(string username, Exception ex) => new(username, $"@{username}: {ex.Message.Truncate(MaxErrorChars, "…")}");

    // A source removed in the bot leaves its cursor behind; a later re-add must start as a new source, not replay the gap.
    private async Task TryForgetRemovedSourcesAsync(AgentOptions settings, CancellationToken ct)
    {
        try
        {
            await cursors.DeleteExceptAsync(settings.SourceList, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Cursors of removed sources could not be cleaned up");
        }
    }

    private async Task<IReadOnlyList<string>> TryGetUnverifiedAsync(CancellationToken ct)
    {
        try
        {
            return await editor.UnverifiedSourcesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Unverified sources could not be listed");
            return [];
        }
    }
}
