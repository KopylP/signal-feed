using System.Text.Json;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Feedback;
using PostAgent.Shared.Feedback.Infrastructure;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Shared.Feedback.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobFeedbackStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private BlobContainerClient _container = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private BlobClient Blob => _container.GetBlobClient(StorageNames.FeedbackBlob);

    private BlobFeedbackStore Store() => new(azurite.CreateBlobServiceClient(), NullLogger<BlobFeedbackStore>.Instance);

    private static FeedbackItem Vote(string postId, FeedbackVote vote = FeedbackVote.Up) => new(postId, "src", "Тема", vote, TestClock.Now);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        _container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.SettingsContainer, cancellationToken: Ct)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task LoadAsync_WhenNoVoteWasSaved_ReturnsEmptyList()
    {
        // Act
        var votes = await Store().LoadAsync(Ct);

        // Assert
        Assert.Empty(votes);
    }

    [Fact]
    public async Task RecordAsync_WhenPostWasVotedOn_ReplacesOldVote()
    {
        // Arrange
        await Store().RecordAsync(Vote("a"), Ct);
        await Store().RecordAsync(Vote("b"), Ct);

        // Act
        await Store().RecordAsync(Vote("a", FeedbackVote.Down), Ct);

        // Assert
        Assert.Equal([Vote("b"), Vote("a", FeedbackVote.Down)], await Store().LoadAsync(Ct));
    }

    [Fact]
    public async Task RecordAsync_WhenFileIsDamaged_ReplacesIt()
    {
        // Arrange
        await Blob.UploadAsync(BinaryData.FromString("not json"), overwrite: true, Ct);

        // Act
        await Store().RecordAsync(Vote("a"), Ct);

        // Assert
        Assert.Equal([Vote("a")], JsonSerializer.Deserialize<List<FeedbackItem>>((await Blob.DownloadContentAsync(Ct)).Value.Content.ToString(), FeedbackJson.Options));
    }
}
