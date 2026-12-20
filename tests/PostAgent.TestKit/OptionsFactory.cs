using PostAgent.Shared.Settings;

namespace PostAgent.TestKit;

public static class OptionsFactory
{
    public static AgentOptions Default(Action<AgentOptions>? configure = null)
    {
        var options = new AgentOptions();
        configure?.Invoke(options);
        return options;
    }

    // Options the host would start with: two sources (news, chat) and every required key set to any valid value.
    public static AgentOptions Valid(Action<AgentOptions>? configure = null) =>
        Default(o =>
        {
            o.Sources = "news,chat";
            o.OpenAIApiKey = Any.String("sk-");
            o.TelegramBotToken = Any.String("bot-token-");
            o.TelegramPairingKey = Any.String("pairing-key-");
            o.TelegramWebhookSecret = Any.String("webhook_secret-");
            o.TelegramApiId = Any.Of<int>();
            o.TelegramApiHash = Any.String("hash-");
            configure?.Invoke(o);
        });
}
