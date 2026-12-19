using System.Text;
using Azure.Storage.Queues;
using PostAgent.Digest;
using PostAgent.Digest.Infrastructure;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Digest.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class DigestRequestQueueTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly DigestRequest Request = new(TestChats.Owner, TestClock.Now.AddHours(-24), TestClock.Now);

    private readonly QueueClient _queue = azurite.CreateQueueClient(StorageNames.DigestRequestQueue);

    public async ValueTask InitializeAsync() => await azurite.ResetAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EnqueueAsync_WhenQueueDoesNotExist_CreatesQueueAndStoresRequest()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var digestQueue = new DigestRequestQueue(_queue);

        // Act
        await digestQueue.EnqueueAsync(Request, ct);

        // Assert
        var message = Assert.Single((await _queue.ReceiveMessagesAsync(maxMessages: 32, cancellationToken: ct)).Value);
        Assert.Equal(Request, DigestRequest.Parse(message.Body.ToString()));
    }

    [Fact]
    public async Task EnqueueAsync_Always_SetsThirtyMinuteTimeToLive()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var digestQueue = new DigestRequestQueue(_queue);

        // Act
        await digestQueue.EnqueueAsync(Request, ct);

        // Assert
        var message = Assert.Single((await _queue.PeekMessagesAsync(maxMessages: 32, cancellationToken: ct)).Value);
        Assert.Equal(TimeSpan.FromMinutes(30), message.ExpiresOn - message.InsertedOn);
    }

    [Fact]
    public async Task EnqueueAsync_WithProductionQueueOptions_WritesBase64BodyTheTriggerCanRead()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var digestQueue = new DigestRequestQueue(_queue);
        var raw = new QueueClient(azurite.ConnectionString, StorageNames.DigestRequestQueue);

        // Act
        await digestQueue.EnqueueAsync(Request, ct);

        // Assert
        var message = Assert.Single((await raw.PeekMessagesAsync(maxMessages: 32, cancellationToken: ct)).Value);
        Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes(Request.ToMessage())), message.Body.ToString());
    }
}
