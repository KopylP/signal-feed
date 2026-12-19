using Azure.Storage.Queues;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Login;
using PostAgent.Login.Infrastructure;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;
using PostAgent.TestKit.Login;

namespace PostAgent.IntegrationTests.Login.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class LoginQueueTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly QueueClient _queue = azurite.CreateQueueClient(StorageNames.LoginQueue);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        await _queue.CreateAsync(cancellationToken: Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EnqueueAsync_Always_StoresRequestTheLoginFunctionCanParse()
    {
        // Arrange
        var request = new LoginRequest(LoginAttemptFactory.Id, TestChats.Owner);

        // Act
        await new LoginQueue(_queue).EnqueueAsync(request, Ct);

        // Assert
        var message = Assert.Single((await _queue.ReceiveMessagesAsync(maxMessages: 32, cancellationToken: Ct)).Value);
        Assert.Equal(request, LoginRequest.Parse(message.Body.ToString()));
    }

    [Fact]
    public async Task EnqueueAsync_Always_ExpiresMessageAfterTenMinutes()
    {
        // The attempt lives five minutes: a message that waited longer has nothing left to do.
        // Act
        await new LoginQueue(_queue).EnqueueAsync(new LoginRequest(LoginAttemptFactory.Id, TestChats.Owner), Ct);

        // Assert
        var message = Assert.Single((await _queue.PeekMessagesAsync(maxMessages: 32, cancellationToken: Ct)).Value);
        Assert.Equal(TimeSpan.FromMinutes(10), message.ExpiresOn - message.InsertedOn);
    }
}
