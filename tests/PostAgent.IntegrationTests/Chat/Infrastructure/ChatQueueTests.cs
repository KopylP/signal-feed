using Azure.Storage.Queues;
using PostAgent.Chat.Infrastructure;
using PostAgent.Chat.Intake;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Chat.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class ChatQueueTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly QueueClient _queue = azurite.CreateQueueClient(StorageNames.ChatQueue);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        await _queue.CreateAsync(cancellationToken: Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EnqueueAsync_Always_StoresRequestTheChatFunctionCanParse()
    {
        // Arrange
        var request = new ChatRequest(Any.Of<int>(), Any.String("що нового? "), Any.String(), TestChats.Owner, TestClock.Now, new QuestionImage(Any.String("photo-"), "image/jpeg"));

        // Act
        await new ChatQueue(_queue).EnqueueAsync(request, Ct);

        // Assert
        var message = Assert.Single((await _queue.ReceiveMessagesAsync(maxMessages: 32, cancellationToken: Ct)).Value);
        Assert.Equal(request, ChatRequest.Parse(message.Body.ToString()));
    }

    [Fact]
    public async Task EnqueueAsync_Always_ExpiresMessageAfterOneHour()
    {
        // A question answered hours later would only confuse the reader.
        // Arrange
        var request = new ChatRequest(Any.Of<int>(), Any.String("що нового? "), Any.String(), TestChats.Owner);

        // Act
        await new ChatQueue(_queue).EnqueueAsync(request, Ct);

        // Assert
        var message = Assert.Single((await _queue.PeekMessagesAsync(maxMessages: 32, cancellationToken: Ct)).Value);
        Assert.Equal(TimeSpan.FromHours(1), message.ExpiresOn - message.InsertedOn);
    }
}
