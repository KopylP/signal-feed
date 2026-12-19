using Azure.Storage.Blobs;
using Microsoft.Extensions.Options;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Login.Infrastructure;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;
using PostAgent.TestKit.TelegramSession;

namespace PostAgent.IntegrationTests.Login.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobSessionStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly byte[] NewSession = [4, 5, 6];

    private BlobContainerClient _container = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        _container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.DefaultSessionContainer, cancellationToken: Ct)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private BlobClient SessionBlob => _container.GetBlobClient(StorageNames.SessionBlob);

    [Fact]
    public async Task SaveAsync_WhenSessionExists_ReplacesItWithSealedNewOne()
    {
        // The same blob TgLogin writes and the collector reads.
        // Arrange
        await SessionBlob.UploadAsync(BinaryData.FromBytes([1, 2, 3]), Ct);
        var store = new BlobSessionStore(azurite.CreateBlobServiceClient(), new PrefixCipher(), Options.Create(OptionsFactory.Valid()));

        // Act
        await store.SaveAsync(NewSession, Ct);

        // Assert
        var stored = (await SessionBlob.DownloadContentAsync(Ct)).Value.Content.ToArray();
        Assert.Equal(PrefixCipher.Seal(NewSession, StorageNames.SessionBlob), stored);
    }
}
