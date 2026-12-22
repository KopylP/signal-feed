using Azure.Storage.Queues;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.Shared.Posts.Infrastructure;

public static class PostQueueServices
{
    // One IPostQueue per stage, keyed by the queue name. The client of the scoring queue is the unkeyed one (StorageServices).
    public static IServiceCollection AddPostQueues(this IServiceCollection services) =>
        services
            .AddKeyedSingleton<IPostQueue>(StorageNames.DeduplicationQueue,
                (sp, _) => new PostQueue(sp.GetRequiredKeyedService<QueueClient>(StorageNames.DeduplicationQueue)))
            .AddKeyedSingleton<IPostQueue>(StorageNames.ScoringQueue, (sp, _) => new PostQueue(sp.GetRequiredService<QueueClient>()));
}
