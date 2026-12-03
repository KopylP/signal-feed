using Microsoft.Azure.Functions.Worker;

namespace PostAgent.DailySummary;

public sealed class DailySummaryFunction(DailySummaryJob job)
{
    // Every step can be repeated (the summaries are rewritten, the cleanup request is the same), and without a success nothing old is deleted.
    [Function(nameof(DailySummaryFunction))]
    [FixedDelayRetry(3, "00:05:00")]
    public Task Run([TimerTrigger("%DailySummarySchedule%")] TimerInfo timer, CancellationToken ct) => job.RunAsync(ct);
}
