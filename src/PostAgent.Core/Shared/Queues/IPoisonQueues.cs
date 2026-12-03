namespace PostAgent.Shared.Queues;

public interface IPoisonQueues
{
    // Only the trigger queues whose poison queue is not empty, in the order of StorageNames.TriggerQueues.
    Task<IReadOnlyList<PoisonQueueCount>> CountAsync(CancellationToken ct);
}
