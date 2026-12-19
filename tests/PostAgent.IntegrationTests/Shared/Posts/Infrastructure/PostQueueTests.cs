using Azure.Storage.Queues;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Posts.Infrastructure;

namespace PostAgent.IntegrationTests.Shared.Posts.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class PostQueueTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly QueueClient _queue = azurite.CreateQueueClient(StorageNames.ScoringQueue);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        await _queue.CreateAsync(cancellationToken: Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EnqueueAsync_ForPosts_SendsThemInBatchesTheConsumerCanParse()
    {
        // Arrange
        var refs = Enumerable.Range(1, 5).Select(i => new PostRef("2026-11-24", $"src_{i}")).ToList();

        // Act
        await new PostQueue(_queue).EnqueueAsync(refs, batchSize: 2, Ct);

        // Assert
        var messages = (await _queue.ReceiveMessagesAsync(maxMessages: 32, cancellationToken: Ct)).Value;
        Assert.Equal([2, 2, 1], messages.Select(m => PostQueue.Parse(m.Body.ToString()).Count));
        Assert.Equal(refs, messages.SelectMany(m => PostQueue.Parse(m.Body.ToString())).OrderBy(r => r.RowKey, StringComparer.Ordinal));
    }

    [Fact]
    public async Task EnqueueAsync_WhenThereAreNoPosts_SendsNothing()
    {
        // Act
        await new PostQueue(_queue).EnqueueAsync([], batchSize: 2, Ct);

        // Assert
        Assert.Empty((await _queue.PeekMessagesAsync(maxMessages: 32, cancellationToken: Ct)).Value);
    }
}
