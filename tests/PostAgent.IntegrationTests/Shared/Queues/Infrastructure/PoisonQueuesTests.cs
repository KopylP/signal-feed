using Azure.Storage.Queues;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Queues;
using PostAgent.Shared.Queues.Infrastructure;

namespace PostAgent.IntegrationTests.Shared.Queues.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class PoisonQueuesTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private QueueServiceClient Service() => new(azurite.ConnectionString, StorageServices.QueueOptions());

    public async ValueTask InitializeAsync() => await azurite.ResetAsync(Ct);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task PoisonAsync(string queue, int messages)
    {
        var poison = azurite.CreateQueueClient(StorageNames.PoisonQueue(queue));
        await poison.CreateAsync(cancellationToken: Ct);
        for (var i = 0; i < messages; i++)
        {
            await poison.SendMessageAsync("{}", Ct);
        }
    }

    [Fact]
    public async Task CountAsync_WhenNoPoisonQueueExists_ReturnsNothing()
    {
        // The host creates a poison queue only when it first moves a message there.
        // Act
        var counts = await new PoisonQueues(Service()).CountAsync(Ct);

        // Assert
        Assert.Empty(counts);
    }

    [Fact]
    public async Task CountAsync_WhenPoisonQueuesHoldMessages_CountsOnlyThoseThatDo()
    {
        // Arrange
        await PoisonAsync(StorageNames.ScoringQueue, messages: 2);
        await PoisonAsync(StorageNames.ChatQueue, messages: 0);

        // Act
        var counts = await new PoisonQueues(Service()).CountAsync(Ct);

        // Assert
        Assert.Equal([new PoisonQueueCount(StorageNames.ScoringQueue, 2)], counts);
    }
}
