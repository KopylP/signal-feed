using Azure.Identity;
using PostAgent.Shared.TelegramSession;
using PostAgent.Shared.TelegramSession.Infrastructure;

namespace PostAgent.UnitTests.Shared.TelegramSession.Infrastructure;

public sealed class KeyVaultKeyWrapperTests
{
    private const string KeyId = "https://kv-signal.vault.azure.net/keys/tg-session";

    // A credential that is never used: every case below must fail before any call to Key Vault.
    private static readonly ClientSecretCredential Unused = new("00000000-0000-0000-0000-000000000000", "client", "secret");

    [Theory]
    [InlineData("https://evil.vault.azure.net/keys/tg-session/v1")]
    [InlineData("https://kv-signal.vault.azure.net/keys/other/v1")]
    [InlineData("https://kv-signal.vault.azure.net/keys/tg-session/v1/../../other/v1")]
    [InlineData("https://kv-signal.vault.azure.net/keys/tg-session-2/v1")]
    public async Task UnwrapAsync_WhenBlobNamesAnotherKey_RefusesBeforeCallingKeyVault(string keyId)
    {
        // Act
        var unwrap = () => new KeyVaultKeyWrapper(KeyId, Unused).UnwrapAsync(new WrappedKey(keyId, [1]), TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(unwrap);
    }

    [Theory]
    [InlineData("http://kv-signal.vault.azure.net/keys/tg-session")]
    [InlineData("https://kv-signal.vault.azure.net/keys/tg-session/v1")]
    [InlineData("https://kv-signal.vault.azure.net/secrets/tg-session")]
    public void Constructor_WhenIdIsNotVersionlessKey_Throws(string keyId)
    {
        // Act
        var create = () => new KeyVaultKeyWrapper(keyId, Unused);

        // Assert
        Assert.Throws<ArgumentException>(create);
    }
}
