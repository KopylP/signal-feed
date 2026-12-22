using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using PostAgent.Shared.Ai.Infrastructure;
using PostAgent.Shared.Settings;
using PostAgent.Shared.Stats;

namespace PostAgent.Shared.Ai;

public static class AiServices
{
    // Key of the chat client: the chat feature uses a stronger model than scoring and the digest (which use the unkeyed one).
    public const string ChatClientKey = "chat";

    // The provider is changed only in the clients made here (OpenAIClients); the model is picked on every request (ModelSelectingChatClient), so the bot can change it.
    public static IServiceCollection AddAi(this IServiceCollection services)
    {
        services.AddChatClient(sp =>
        {
            var settings = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
            return Recording(sp, "scoring", new ModelSelectingChatClient(
                OpenAIClients.CreateScoringClient(settings),
                sp.GetRequiredService<IEffectiveOptions>(),
                o => o.OpenAIModel,
                o => o.OpenAIReasoningEffort));
        });
        services.AddKeyedChatClient(ChatClientKey, sp => Recording(sp, "chat", new ModelSelectingChatClient(
            OpenAIClients.CreateChatClient(sp.GetRequiredService<IOptions<AgentOptions>>().Value),
            sp.GetRequiredService<IEffectiveOptions>(),
            o => o.OpenAIChatModel)));
        services.AddEmbeddingGenerator(sp => OpenAIClients.CreateEmbeddingGenerator(sp.GetRequiredService<IOptions<AgentOptions>>().Value));
        return services;
    }

    private static IChatClient Recording(IServiceProvider sp, string purpose, IChatClient inner) => new UsageRecordingChatClient(
        inner, sp.GetRequiredService<IUsageStore>(), sp.GetRequiredService<TimeProvider>(), purpose, sp.GetRequiredService<ILogger<UsageRecordingChatClient>>());
}
