using Azure;
using Azure.Storage.Queues;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.Shared.Queues.Infrastructure;

public sealed class PoisonQueues(QueueServiceClient service) : IPoisonQueues
{
    public async Task<IReadOnlyList<PoisonQueueCount>> CountAsync(CancellationToken ct)
    {
        var counts = new List<PoisonQueueCount>();
        foreach (var queue in StorageNames.TriggerQueues)
        {
            if (await CountAsync(StorageNames.PoisonQueue(queue), ct) is > 0 and var messages)
            {
                counts.Add(new PoisonQueueCount(queue, messages));
            }
        }

        return counts;
    }

    // The host creates a poison queue only when it first moves a message there, so a missing one is empty.
    private async Task<int> CountAsync(string poisonQueue, CancellationToken ct)
    {
        try
        {
            return (await service.GetQueueClient(poisonQueue).GetPropertiesAsync(ct)).Value.ApproximateMessagesCount;
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return 0;
        }
    }
}
