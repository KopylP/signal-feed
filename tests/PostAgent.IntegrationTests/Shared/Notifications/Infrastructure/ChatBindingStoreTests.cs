using Azure.Data.Tables;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Notifications.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Shared.Notifications.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class ChatBindingStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly long Owner = TestChats.Owner;
    private const long SecondChat = 43;

    private readonly TableServiceClient _tables = azurite.CreateTableServiceClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private TableClient Table => _tables.GetTableClient(StorageNames.ChatBindingTable);

    private ChatBindingStore Store() => new(_tables);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        await Table.CreateAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task TryBindAsync_WhenChatIsNew_AddsItAfterTheOthers()
    {
        // Arrange
        await Store().TryBindAsync(Owner, 5, Ct);

        // Act
        var result = await Store().TryBindAsync(SecondChat, 5, Ct);

        // Assert
        Assert.Equal(BindResult.Added, result);
        Assert.Equal([Owner, SecondChat], await Store().GetAllAsync(Ct));
    }

    [Fact]
    public async Task TryBindAsync_WhenChatIsBound_KeepsOneRow()
    {
        // Arrange
        await Store().TryBindAsync(Owner, 5, Ct);

        // Act
        var result = await Store().TryBindAsync(Owner, 5, Ct);

        // Assert
        Assert.Equal(BindResult.AlreadyBound, result);
        Assert.Equal([Owner], await Store().GetAllAsync(Ct));
    }

    [Fact]
    public async Task TryBindAsync_WhenLimitIsReached_AddsNothing()
    {
        // Arrange
        await Store().TryBindAsync(Owner, 1, Ct);

        // Act
        var result = await Store().TryBindAsync(SecondChat, 1, Ct);

        // Assert
        Assert.Equal(BindResult.Full, result);
        Assert.Equal([Owner], await Store().GetAllAsync(Ct));
    }

    [Fact]
    public async Task GetAllAsync_WhenNothingIsBound_ReturnsEmptyList()
    {
        // Act
        var chats = await Store().GetAllAsync(Ct);

        // Assert
        Assert.Empty(chats);
    }

    [Fact]
    public async Task TryBindAsync_WhenRowOfEarlierVersionIsStored_CountsItAsBoundChat()
    {
        // The earlier version kept one row with the row key "digest".
        // Arrange
        await Table.AddEntityAsync(new TableEntity("chat", "digest") { ["ChatId"] = Owner }, Ct);

        // Act
        var results = (await Store().TryBindAsync(Owner, 5, Ct), await Store().TryBindAsync(SecondChat, 5, Ct));

        // Assert
        Assert.Equal((BindResult.AlreadyBound, BindResult.Added), results);
        Assert.Equal([Owner, SecondChat], await Store().GetAllAsync(Ct));
    }
}
