using Azure.Storage.Blobs;
using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Topics.Infrastructure;

namespace PostAgent.IntegrationTests.Shared.Topics.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobFollowedTopicStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private BlobContainerClient _container = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private BlobFollowedTopicStore Store() => new(azurite.CreateBlobServiceClient(), NullLogger<BlobFollowedTopicStore>.Instance);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        _container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.SettingsContainer, cancellationToken: Ct)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task LoadAsync_WhenNothingWasSaved_ReturnsNoTopics()
    {
        // Act
        var topics = await Store().LoadAsync(Ct);

        // Assert
        Assert.Empty(topics);
    }

    [Fact]
    public async Task SaveAsync_ForTopics_KeepsEachVector()
    {
        // Arrange
        await Store().SaveAsync("google update", [1f, 0f], Ct);

        // Act
        await Store().SaveAsync("yandex", [0f, 1f], Ct);

        // Assert
        var topics = await Store().LoadAsync(Ct);
        Assert.Equal([1f, 0f], topics["google update"]);
        Assert.Equal([0f, 1f], topics["yandex"]);
    }

    [Fact]
    public async Task SaveAsync_WhenPhraseDiffersOnlyInCase_ReplacesOldVector()
    {
        // Arrange
        await Store().SaveAsync("Google Update", [1f, 0f], Ct);

        // Act
        await Store().SaveAsync("google update", [0f, 1f], Ct);

        // Assert
        var topic = Assert.Single(await Store().LoadAsync(Ct));
        Assert.Equal("google update", topic.Key);
        Assert.Equal([0f, 1f], topic.Value);
    }

    [Fact]
    public async Task SaveAsync_WhenFileIsDamaged_ReplacesIt()
    {
        // Arrange
        await _container.GetBlobClient(StorageNames.FollowedTopicsBlob).UploadAsync(BinaryData.FromString("not json"), overwrite: true, Ct);

        // Act
        await Store().SaveAsync("yandex", [0f, 1f], Ct);

        // Assert
        Assert.Equal(["yandex"], (await Store().LoadAsync(Ct)).Keys);
    }
}
