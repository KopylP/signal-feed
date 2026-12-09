using PostAgent.Shared.Notifications;

namespace PostAgent.Stats;

public static class StatsServices
{
    public static IServiceCollection AddStats(this IServiceCollection services) =>
        services.AddScoped<IIncomingMessageHandler, StatsInbox>();
}
