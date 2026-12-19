using Azure.Storage.Blobs;
using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Settings;
using PostAgent.Shared.Settings.Infrastructure;

namespace PostAgent.IntegrationTests.Shared.Settings.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobOverridesStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly SettingsOverrides DigestOfNine = SettingsOverrides.Empty with { Values = new Dictionary<string, string> { ["DigestSize"] = "9" } };

    private BlobContainerClient _container = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private BlobClient Blob => _container.GetBlobClient(StorageNames.SettingsBlob);

    private BlobOverridesStore Store() => new(azurite.CreateBlobServiceClient(), NullLogger<BlobOverridesStore>.Instance);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        _container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.SettingsContainer, cancellationToken: Ct)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task LoadAsync_WhenNothingWasSaved_ReturnsNull()
    {
        // Act
        var handle = await Store().LoadAsync(Ct);

        // Assert
        Assert.Null(handle);
    }

    [Fact]
    public async Task TrySaveAsync_WhenBlobIsNew_SavesWhatLoadReads()
    {
        // Act
        var saved = await Store().TrySaveAsync(null, DigestOfNine, Ct);

        // Assert
        Assert.True(saved);
        var handle = await Store().LoadAsync(Ct);
        Assert.Equal("9", handle!.Value.Values["DigestSize"]);
        Assert.False(handle.Unreadable);
    }

    [Fact]
    public async Task TrySaveAsync_WhenBlobChangedSinceLoad_RefusesAndKeepsOtherWrite()
    {
        // Arrange
        await Store().TrySaveAsync(null, SettingsOverrides.Empty, Ct);
        var stale = await Store().LoadAsync(Ct);
        await Store().TrySaveAsync(await Store().LoadAsync(Ct), DigestOfNine, Ct);

        // Act
        var saved = await Store().TrySaveAsync(stale, SettingsOverrides.Empty, Ct);

        // Assert
        Assert.False(saved);
        Assert.Equal("9", (await Store().LoadAsync(Ct))!.Value.Values["DigestSize"]);
    }

    [Fact]
    public async Task TrySaveAsync_WhenBlobWasCreatedMeanwhile_RefusesToOverwriteIt()
    {
        // Arrange
        await Store().TrySaveAsync(null, DigestOfNine, Ct);

        // Act
        var saved = await Store().TrySaveAsync(null, SettingsOverrides.Empty, Ct);

        // Assert
        Assert.False(saved);
    }

    [Fact]
    public async Task LoadAsync_WhenBlobIsDamaged_FlagsItUnreadableWithItsETag()
    {
        // Arrange
        await Blob.UploadAsync(BinaryData.FromString("not json"), overwrite: true, Ct);

        // Act
        var handle = await Store().LoadAsync(Ct);

        // Assert
        Assert.True(handle!.Unreadable);
        Assert.Empty(handle.Value.Values);
        Assert.True(await Store().TrySaveAsync(handle, SettingsOverrides.Empty, Ct));
    }
}
