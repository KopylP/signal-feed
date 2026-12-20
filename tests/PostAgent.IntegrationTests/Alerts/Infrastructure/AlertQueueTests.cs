using Azure.Storage.Queues;
using PostAgent.Alerts;
using PostAgent.Alerts.Infrastructure;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Alerts.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class AlertQueueTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly QueueClient _queue = azurite.CreateQueueClient(StorageNames.AlertQueue);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(TestContext.Current.CancellationToken);
        await _queue.CreateAsync(cancellationToken: TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EnqueueAsync_Always_StoresRequestTheSenderFunctionCanParse()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var request = new AlertRequest(Any.Of<AlertKind>(), [new AlertedPost(Any.String(), Any.String("w"), Any.String("topic "))]);

        // Act
        await new AlertQueue(_queue).EnqueueAsync(request, ct);

        // Assert
        var message = Assert.Single((await _queue.ReceiveMessagesAsync(maxMessages: 32, cancellationToken: ct)).Value);
        var parsed = AlertRequest.Parse(message.Body.ToString());
        Assert.NotNull(parsed);
        Assert.Equal(request.Kind, parsed.Kind);
        Assert.Equal(request.Posts, parsed.Posts);
    }
}
