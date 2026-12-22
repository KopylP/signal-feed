using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.TelegramSession.Infrastructure;

namespace PostAgent.Shared.TelegramSession;

public static class SessionCipherServices
{
    // In Azure (identity-based storage) the key is required: the app does not start rather than store a session in clear.
    public static IServiceCollection AddSessionCipher(this IServiceCollection services, IConfiguration config)
    {
        var keyId = config["SessionKeyId"];
        if (!string.IsNullOrWhiteSpace(keyId))
        {
            return services.AddSingleton<ISessionCipher>(new EnvelopeCipher(KeyVaultKeyWrapper.WithDefaultCredential(keyId)));
        }

        if (StorageServices.IsLocal(config))
        {
            return services.AddSingleton<ISessionCipher, UnencryptedLocalCipher>();
        }

        throw new InvalidOperationException("Set SessionKeyId: the Telegram session is encrypted with a Key Vault key (ADR-0017).");
    }
}
