using PostAgent.Shared.TelegramSession;

namespace PostAgent.UnitTests.Mocks;

public static class KeyWrapperMock
{
    public const string KeyId = "https://kv-test.vault.azure.net/keys/tg-session/v1";
    public const string RotatedKeyId = "https://kv-test.vault.azure.net/keys/tg-session/v2";

    // Key Vault wraps with the current version of the key ("keyId"); any version unwraps. The wrap here only reverses the bytes.
    public static Mock<IKeyWrapper> SetupKeyVault(this Mock<IKeyWrapper> vault, string keyId = KeyId)
    {
        vault.Setup(v => v.WrapAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ReturnsAsync((byte[] key, CancellationToken _) => Wrapped(keyId, key));
        vault.Setup(v => v.Wrap(It.IsAny<byte[]>())).Returns((byte[] key) => Wrapped(keyId, key));
        vault.Setup(v => v.UnwrapAsync(It.IsAny<WrappedKey>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WrappedKey wrapped, CancellationToken _) => wrapped.Key.Reverse().ToArray());
        return vault;
    }

    private static WrappedKey Wrapped(string keyId, byte[] key) => new(keyId, key.Reverse().ToArray());
}
