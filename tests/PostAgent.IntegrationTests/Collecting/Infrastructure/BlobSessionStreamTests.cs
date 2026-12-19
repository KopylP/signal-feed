using System.Text;
using Azure.Storage.Blobs;
using PostAgent.Collecting.Infrastructure;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.TelegramSession;

namespace PostAgent.IntegrationTests.Collecting.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobSessionStreamTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly byte[] Session = Encoding.UTF8.GetBytes("session-bytes");
    private static readonly byte[] NewSession = Encoding.UTF8.GetBytes("new-session");
    private static readonly byte[] EncryptedMark = Encoding.UTF8.GetBytes("enc:");

    private BlobContainerClient _container = null!;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(TestContext.Current.CancellationToken);
        _container = (await azurite.CreateBlobServiceClient()
            .CreateBlobContainerAsync(StorageNames.DefaultSessionContainer, cancellationToken: TestContext.Current.CancellationToken)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private BlobClient SessionBlob => _container.GetBlobClient(StorageNames.SessionBlob);

    private static byte[] Encrypted(byte[] plain) => [.. EncryptedMark, .. plain];

    private async Task<byte[]> StoredAsync(CancellationToken ct) => (await SessionBlob.DownloadContentAsync(ct)).Value.Content.ToArray();

    [Fact]
    public async Task LoadAsync_WhenSessionBlobIsMissing_ThrowsAndAsksToSignIn()
    {
        // Act
        var error = await Record.ExceptionAsync(() => BlobSessionStream.LoadAsync(_container, new UnencryptedLocalCipher(), TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Contains("/login", error.Message);
    }

    [Fact]
    public async Task LoadAsync_WhenSessionIsStored_ReadsItsBytes()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await SessionBlob.UploadAsync(BinaryData.FromBytes(Session), ct);

        // Act
        await using var stream = await BlobSessionStream.LoadAsync(_container, new UnencryptedLocalCipher(), ct);

        // Assert
        Assert.Equal(Session, stream.ToArray());
        Assert.False(stream.WasUnencrypted);
    }

    [Fact]
    public async Task LoadAsync_WhenStoredSessionIsInClearButCipherEncrypts_StoresItEncryptedRightAway()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await SessionBlob.UploadAsync(BinaryData.FromBytes(Session), ct);

        // Act
        await using var stream = await BlobSessionStream.LoadAsync(_container, new MarkingCipher(), ct);

        // Assert
        Assert.True(stream.WasUnencrypted);
        Assert.Equal(Session, stream.ToArray());
        Assert.Equal(Encrypted(Session), await StoredAsync(ct));
    }

    [Fact]
    public async Task Flush_WhenLibraryChangesSession_UploadsItThroughCipher()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await SessionBlob.UploadAsync(BinaryData.FromBytes(Session), ct);
        await using var stream = await BlobSessionStream.LoadAsync(_container, new MarkingCipher(), ct);
        stream.SetLength(0);
        stream.Write(NewSession);

        // Act
        stream.Flush();

        // Assert
        Assert.Equal(Encrypted(NewSession), await StoredAsync(ct));
    }

    // Marks what it "encrypts" with a prefix, so a test sees which bytes went through it; what it stores is never a sealed envelope.
    private sealed class MarkingCipher : ISessionCipher
    {
        public bool Encrypts => true;

        public Task<byte[]> ProtectAsync(byte[] plaintext, string purpose, CancellationToken ct) => Task.FromResult(Protect(plaintext, purpose));

        public byte[] Protect(byte[] plaintext, string purpose) => Encrypted(plaintext);

        public Task<byte[]> UnprotectAsync(byte[] data, string purpose, CancellationToken ct) => Task.FromResult(data);
    }
}
