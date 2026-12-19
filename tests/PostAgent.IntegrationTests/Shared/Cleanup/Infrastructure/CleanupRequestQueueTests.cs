using Azure.Storage.Queues;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Cleanup;
using PostAgent.Shared.Cleanup.Infrastructure;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.IntegrationTests.Shared.Cleanup.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class CleanupRequestQueueTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly QueueClient _queue = azurite.CreateQueueClient(StorageNames.CleanupRequestQueue);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await azurite.ResetAsync(Ct);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EnqueueAsync_WhenQueueDoesNotExistYet_CreatesItAndStoresRequestTheCleanupCanParse()
    {
        // Arrange
        var request = CleanupRequest.For(new DateOnly(2026, 11, 23));

        // Act
        await new CleanupRequestQueue(_queue).EnqueueAsync(request, Ct);

        // Assert
        var message = Assert.Single((await _queue.ReceiveMessagesAsync(maxMessages: 32, cancellationToken: Ct)).Value);
        Assert.Equal(request, CleanupRequest.Parse(message.Body.ToString()));
    }

    [Fact]
    public async Task EnqueueAsync_Always_ExpiresMessageAfterOneDay()
    {
        // A stale request is replaced by the one the next daily summary queues.
        // Act
        await new CleanupRequestQueue(_queue).EnqueueAsync(CleanupRequest.For(new DateOnly(2026, 11, 23)), Ct);

        // Assert
        var message = Assert.Single((await _queue.PeekMessagesAsync(maxMessages: 32, cancellationToken: Ct)).Value);
        Assert.Equal(TimeSpan.FromDays(1), message.ExpiresOn - message.InsertedOn);
    }
}
