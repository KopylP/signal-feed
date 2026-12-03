using Microsoft.Azure.Functions.Worker;

namespace PostAgent.Digest;

public sealed class DigestFunction(DigestJob job)
{
    // A lost digest loses the day: the window is 26 hours and the next run is a day away. DigestJob fails only while nothing was sent.
    [Function(nameof(DigestFunction))]
    [FixedDelayRetry(3, "00:05:00")]
    public Task Run([TimerTrigger("%DigestSchedule%")] TimerInfo timer, CancellationToken ct) => job.RunAsync(ct);
}
