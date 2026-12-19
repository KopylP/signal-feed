using System.Security.Cryptography;
using PostAgent.Shared.TelegramSession;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.TelegramSession;

public sealed class EnvelopeCipherTests
{
    private const string Purpose = "wtelegram.session";

    private readonly Mock<IKeyWrapper> _vault = new Mock<IKeyWrapper>().SetupKeyVault();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Protect_AfterProtectAsync_ReusesProcessDataKey()
    {
        // Arrange
        var cipher = new EnvelopeCipher(_vault.Object);
        await cipher.ProtectAsync([1, 2, 3], Purpose, Ct);

        // Act
        cipher.Protect([4, 5], Purpose);

        // Assert
        _vault.Verify(v => v.WrapAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
        _vault.Verify(v => v.Wrap(It.IsAny<byte[]>()), Times.Never);
    }

    [Fact]
    public async Task UnprotectAsync_ForBlobOfAnotherProcess_ReturnsPlaintext()
    {
        // Arrange
        var blob = new EnvelopeCipher(_vault.Object).Protect([4, 5], Purpose);

        // Act
        var plaintext = await new EnvelopeCipher(_vault.Object).UnprotectAsync(blob, Purpose, Ct);

        // Assert
        Assert.Equal([4, 5], plaintext);
    }

    [Fact]
    public async Task UnprotectAsync_WhenBlobIsReadRepeatedly_UnwrapsDataKeyOnce()
    {
        // Arrange
        var blob = await new EnvelopeCipher(_vault.Object).ProtectAsync([7], Purpose, Ct);
        var reader = new EnvelopeCipher(_vault.Object);

        // Act
        for (var i = 0; i < 5; i++)
        {
            await reader.UnprotectAsync(blob, Purpose, Ct);
        }

        // Assert
        _vault.Verify(v => v.UnwrapAsync(It.IsAny<WrappedKey>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Protect_AfterKeyRotation_WritesWithNewKeyVersionAndStillReadsOldBlob()
    {
        // A data key read from a blob is for reading only: writing uses the process's own key, so rewritten blobs move to the new version.
        // Arrange
        var oldBlob = await new EnvelopeCipher(_vault.Object).ProtectAsync([7], Purpose, Ct);
        var session = new EnvelopeCipher(new Mock<IKeyWrapper>().SetupKeyVault(KeyWrapperMock.RotatedKeyId).Object);
        var old = await session.UnprotectAsync(oldBlob, Purpose, Ct);

        // Act
        var rewritten = session.Protect(old, Purpose);

        // Assert
        Assert.Equal(KeyWrapperMock.RotatedKeyId, SessionEnvelope.ReadKey(rewritten).KeyId);
        Assert.Equal([7], old);
    }

    [Fact]
    public async Task UnprotectAsync_WhenBlobIsInClear_Throws()
    {
        // Act
        var read = () => new EnvelopeCipher(_vault.Object).UnprotectAsync([1, 2, 3], Purpose, Ct);

        // Assert
        await Assert.ThrowsAnyAsync<CryptographicException>(read);
    }
}
