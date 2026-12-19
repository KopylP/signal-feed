using Azure.Storage.Queues;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Topics.Infrastructure;

namespace PostAgent.IntegrationTests.Shared.Topics.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class TopicsToFollowQueueTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly QueueClient _queue = azurite.CreateQueueClient(StorageNames.TopicsToFollowQueue);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        await _queue.CreateAsync(cancellationToken: Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EnqueueAsync_ForPhrase_StoresItTheFollowerCanParse()
    {
        // Act
        await new TopicsToFollowQueue(_queue).EnqueueAsync("google \"core\" update", Ct);

        // Assert
        var message = Assert.Single((await _queue.ReceiveMessagesAsync(maxMessages: 32, cancellationToken: Ct)).Value);
        Assert.Equal("google \"core\" update", TopicsToFollowQueue.Parse(message.Body.ToString()));
    }
}
