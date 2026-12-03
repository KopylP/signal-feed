using PostAgent.Shared.Queues;

namespace PostAgent.Tests.Fakes;

internal sealed class FakePoisonQueues(params PoisonQueueCount[] counts) : IPoisonQueues
{
    public Exception? Failure { get; init; }

    public Task<IReadOnlyList<PoisonQueueCount>> CountAsync(CancellationToken ct) =>
        Failure is not null ? throw Failure : Task.FromResult<IReadOnlyList<PoisonQueueCount>>(counts);
}
