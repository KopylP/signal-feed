using System.Security.Cryptography;
using System.Text;
using PostAgent.Shared.TelegramSession;

namespace PostAgent.UnitTests.Shared.TelegramSession;

public sealed class SessionEnvelopeTests
{
    private static readonly WrappedKey Wrapped = new("https://kv-test.vault.azure.net/keys/tg-session/v1", [1, 2, 3, 4]);
    private static readonly byte[] Plaintext = Encoding.UTF8.GetBytes("auth key of the reader account");
    private static readonly byte[] DataKey = SessionEnvelope.NewDataKey();

    private static byte[] Sealed(string purpose = "p") => SessionEnvelope.Seal(DataKey, Wrapped, Plaintext, purpose);

    [Fact]
    public void Seal_ForPlaintext_HidesItAndCarriesWrappedKey()
    {
        // Act
        var blob = Sealed();

        // Assert
        Assert.True(SessionEnvelope.IsSealed(blob));
        Assert.Equal(-1, blob.AsSpan().IndexOf(Plaintext));
        Assert.Equivalent(Wrapped, SessionEnvelope.ReadKey(blob));
    }

    [Fact]
    public void Seal_ForSamePlaintextTwice_UsesFreshNonce()
    {
        // Act
        var (first, second) = (Sealed(), Sealed());

        // Assert
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Open_ForBlobItSealed_ReturnsPlaintext()
    {
        // Act
        var opened = SessionEnvelope.Open(DataKey, Sealed("wtelegram.session"), "wtelegram.session");

        // Assert
        Assert.Equal(Plaintext, opened);
    }

    [Fact]
    public void Open_WhenPurposeDiffers_Throws()
    {
        // Arrange
        var blob = Sealed("login-attempt.json");

        // Act
        var open = () => SessionEnvelope.Open(DataKey, blob, "wtelegram.session");

        // Assert
        Assert.ThrowsAny<CryptographicException>(open);
    }

    [Fact]
    public void Open_WhenKeyIdWasChanged_Throws()
    {
        // Arrange
        var blob = Sealed();
        blob[blob.AsSpan().IndexOf("v1"u8) + 1] = (byte)'2';

        // Act
        var open = () => SessionEnvelope.Open(DataKey, blob, "p");

        // Assert
        Assert.ThrowsAny<CryptographicException>(open);
    }

    [Fact]
    public void Open_WhenCiphertextWasChanged_Throws()
    {
        // Arrange
        var blob = Sealed();
        blob[^1] ^= 1;

        // Act
        var open = () => SessionEnvelope.Open(DataKey, blob, "p");

        // Assert
        Assert.ThrowsAny<CryptographicException>(open);
    }

    [Theory]
    [InlineData("")]
    [InlineData("SFE1")]
    [InlineData("plain session")]
    public void Open_WhenDataIsNotWholeEnvelope_Throws(string data)
    {
        // Act
        var open = () => SessionEnvelope.Open(DataKey, Encoding.UTF8.GetBytes(data), "p");

        // Assert
        Assert.ThrowsAny<CryptographicException>(open);
    }
}
