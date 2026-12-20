using Azure.Storage.Blobs;
using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Chat.Infrastructure;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;

namespace PostAgent.IntegrationTests.Chat.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobChatStateStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly long Owner = TestChats.Owner;

    private BlobContainerClient _container = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        _container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.ChatStateContainer, cancellationToken: Ct)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private BlobChatStateStore Store() => new(azurite.CreateBlobServiceClient(), NullLogger<BlobChatStateStore>.Instance);

    private BlobClient BlobOf(long chatId) => _container.GetBlobClient(StorageNames.ChatStateBlobName(chatId));

    private Task PutAsync(long chatId, ChatState state) => BlobOf(chatId).UploadAsync(BinaryData.FromString(ChatStateJson.Write(state)), Ct);

    private async Task<string> StoredAsync(long chatId) => (await BlobOf(chatId).DownloadContentAsync(Ct)).Value.Content.ToString();

    private static ReportSnapshot ReportOf(DateTimeOffset createdAt) => new("old", createdAt, "Огляд", [], []);

    [Fact]
    public async Task LoadAsync_WhenChatHasNoConversation_ReturnsNull()
    {
        // Act
        var handle = await Store().LoadAsync(Owner, Ct);

        // Assert
        Assert.Null(handle);
    }

    [Fact]
    public async Task LoadAsync_WhenBlobIsUnreadable_ReturnsNull()
    {
        // Arrange
        await BlobOf(Owner).UploadAsync(BinaryData.FromString("not json"), Ct);

        // Act
        var handle = await Store().LoadAsync(Owner, Ct);

        // Assert
        Assert.Null(handle);
    }

    [Fact]
    public async Task LoadAsync_WhenConversationIsStored_ReturnsItWithBlobETag()
    {
        // Arrange
        var state = ChatStateFactory.Conversation(albums: "album-1");
        await PutAsync(Owner, state);
        var etag = (await BlobOf(Owner).GetPropertiesAsync(cancellationToken: Ct)).Value.ETag.ToString();

        // Act
        var handle = await Store().LoadAsync(Owner, Ct);

        // Assert
        Assert.NotNull(handle);
        Assert.Equal(ChatStateJson.Write(state), ChatStateJson.Write(handle.State));
        Assert.Equal(etag, handle.ETag);
    }

    [Fact]
    public async Task StartNewAsync_WhenConversationExists_ReplacesItWithEmptyOneAboutReport()
    {
        // Arrange
        await PutAsync(Owner, ChatStateFactory.Conversation("r1"));
        var report = ChatStateFactory.Report("r2");

        // Act
        await Store().StartNewAsync(Owner, report, Ct);

        // Assert
        Assert.Equal(ChatStateJson.Write(new ChatState(report, [], null)), await StoredAsync(Owner));
    }

    [Fact]
    public async Task TryStartAsync_WhenChatHasNoConversation_CreatesEmptyOne()
    {
        // Arrange
        var report = ChatStateFactory.Report("r2");

        // Act
        var started = await Store().TryStartAsync(Owner, report, Ct);

        // Assert
        Assert.True(started);
        Assert.Equal(ChatStateJson.Write(new ChatState(report, [], null)), await StoredAsync(Owner));
    }

    [Fact]
    public async Task TryStartAsync_WhenConversationExists_ReturnsFalseAndKeepsIt()
    {
        // Arrange
        var existing = ChatStateFactory.Conversation("r1");
        await PutAsync(Owner, existing);

        // Act
        var started = await Store().TryStartAsync(Owner, ChatStateFactory.Report("r2"), Ct);

        // Assert
        Assert.False(started);
        Assert.Equal(ChatStateJson.Write(existing), await StoredAsync(Owner));
    }

    [Fact]
    public async Task TrySaveAsync_WhenNothingChangedSinceLoad_SavesState()
    {
        // Arrange
        await PutAsync(Owner, ChatStateFactory.Conversation(withSession: false));
        var store = Store();
        var loaded = await store.LoadAsync(Owner, Ct);
        var updated = ChatStateFactory.Conversation(withSession: true, albums: "album-1");

        // Act
        var saved = await store.TrySaveAsync(Owner, loaded!, updated, Ct);

        // Assert
        Assert.True(saved);
        Assert.Equal(ChatStateJson.Write(updated), await StoredAsync(Owner));
    }

    [Fact]
    public async Task TrySaveAsync_WhenConversationChangedSinceLoad_ReturnsFalseAndKeepsNewerOne()
    {
        // Arrange
        var conversation = ChatStateFactory.Conversation();
        var newer = ChatStateFactory.Report();
        await PutAsync(Owner, conversation);
        var store = Store();
        var loaded = await store.LoadAsync(Owner, Ct);
        await store.StartNewAsync(Owner, newer, Ct);

        // Act
        var saved = await store.TrySaveAsync(Owner, loaded!, conversation.WithAlbum(Any.String("album-")), Ct);

        // Assert
        Assert.False(saved);
        Assert.Equal(ChatStateJson.Write(new ChatState(newer, [], null)), await StoredAsync(Owner));
    }

    [Fact]
    public async Task DeleteOlderThanAsync_WhenDigestsAreOfDifferentAge_DeletesOnlyConversationsAboutOlderOnes()
    {
        // Arrange
        var otherChat = TestChats.Other();
        await PutAsync(Owner, new ChatState(ReportOf(TestClock.Now.AddDays(-10)), [], null));
        await PutAsync(otherChat, new ChatState(ReportOf(TestClock.Now), [], null));

        // Act
        var deleted = await Store().DeleteOlderThanAsync(TestClock.Now.AddDays(-7), Ct);

        // Assert
        Assert.Equal(1, deleted);
        Assert.False(await BlobOf(Owner).ExistsAsync(Ct));
        Assert.True(await BlobOf(otherChat).ExistsAsync(Ct));
    }

    [Fact]
    public async Task DeleteOlderThanAsync_WhenBlobIsUnreadable_JudgesItByLastWrite()
    {
        // A corrupt blob has no digest date; it must not stay forever.
        // Arrange
        await BlobOf(Owner).UploadAsync(BinaryData.FromString("not json"), Ct);

        // Act
        var deleted = await Store().DeleteOlderThanAsync(DateTimeOffset.UtcNow.AddMinutes(5), Ct);

        // Assert
        Assert.Equal(1, deleted);
        Assert.False(await BlobOf(Owner).ExistsAsync(Ct));
    }

    [Fact]
    public async Task DeleteOlderThanAsync_WhenLegacyBlobIsStale_DeletesItToo()
    {
        // The single "current.json" of the version before ADR-0014.
        // Arrange
        var legacy = _container.GetBlobClient("current.json");
        await legacy.UploadAsync(BinaryData.FromString(ChatStateJson.Write(new ChatState(ReportOf(TestClock.Now.AddDays(-10)), [], null))), Ct);

        // Act
        var deleted = await Store().DeleteOlderThanAsync(TestClock.Now.AddDays(-7), Ct);

        // Assert
        Assert.Equal(1, deleted);
        Assert.False(await legacy.ExistsAsync(Ct));
    }
}
