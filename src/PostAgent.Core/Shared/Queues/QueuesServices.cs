using PostAgent.Shared.Queues.Infrastructure;

namespace PostAgent.Shared.Queues;

public static class QueuesServices
{
    public static IServiceCollection AddPoisonQueues(this IServiceCollection services) =>
        services.AddSingleton<IPoisonQueues, PoisonQueues>();
}
