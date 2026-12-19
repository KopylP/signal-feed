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

    // Options the host would start with: two sources (news, chat) and every required key set to a test value.
    public static AgentOptions Valid(Action<AgentOptions>? configure = null) =>
        Default(o =>
        {
            o.Sources = "news,chat";
            o.OpenAIApiKey = "sk-test";
            o.TelegramBotToken = "bot-token";
            o.TelegramPairingKey = "pairing-key-0123456789";
            o.TelegramWebhookSecret = "webhook_secret-token";
            o.TelegramApiId = 1;
            o.TelegramApiHash = "hash";
            configure?.Invoke(o);
        });
}
