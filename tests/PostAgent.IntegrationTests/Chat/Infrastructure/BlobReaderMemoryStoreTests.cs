using Azure.Storage.Blobs;
using PostAgent.Chat.Infrastructure;
using PostAgent.Chat.Memory;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Chat.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobReaderMemoryStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly long Owner = TestChats.Owner;
    private const long OtherChat = 43;

    private BlobContainerClient _container = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        _container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.SettingsContainer, cancellationToken: Ct)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private BlobReaderMemoryStore Store() => new(azurite.CreateBlobServiceClient());

    private BlobClient NoteBlob(long chatId, string fileName) => _container.GetBlobClient(StorageNames.ReaderMemoryPrefix(chatId) + fileName);

    private BlobClient LegacyBlob => _container.GetBlobClient(StorageNames.LegacyProfileBlobName(Owner));

    private Task PutAsync(BlobClient blob, string text) => blob.UploadAsync(BinaryData.FromString(text), overwrite: true, Ct);

    private async Task<string> TextOfAsync(BlobClient blob) => (await blob.DownloadContentAsync(Ct)).Value.Content.ToString();

    [Fact]
    public async Task ListAsync_WhenChatsHaveNotes_ReturnsOnlyThisChatsNotesSortedByFileName()
    {
        // Arrange
        await PutAsync(NoteBlob(Owner, "topics.md"), "# topics");
        await PutAsync(NoteBlob(Owner, "style.md"), "# style");
        await PutAsync(NoteBlob(OtherChat, "other.md"), "# other");

        // Act
        var notes = await Store().ListAsync(Owner, Ct);

        // Assert
        Assert.Equal([new MemoryNote("style.md", "# style"), new MemoryNote("topics.md", "# topics")], notes.Select(n => n.Note));
        Assert.All(notes, n => Assert.False(string.IsNullOrEmpty(n.ETag)));
    }

    [Fact]
    public async Task TryCreateAsync_WhenNoteIsNew_StoresIt()
    {
        // Act
        var created = await Store().TryCreateAsync(Owner, new MemoryNote("style.md", "# style"), Ct);

        // Assert
        Assert.True(created);
        Assert.Equal("# style", await TextOfAsync(NoteBlob(Owner, "style.md")));
    }

    [Fact]
    public async Task TryCreateAsync_WhenNoteExists_ReturnsFalseAndKeepsIt()
    {
        // Arrange
        await PutAsync(NoteBlob(Owner, "style.md"), "# old");

        // Act
        var created = await Store().TryCreateAsync(Owner, new MemoryNote("style.md", "# new"), Ct);

        // Assert
        Assert.False(created);
        Assert.Equal("# old", await TextOfAsync(NoteBlob(Owner, "style.md")));
    }

    [Fact]
    public async Task TryReplaceAsync_WhenNoteIsUnchangedSinceList_ReplacesText()
    {
        // Arrange
        await PutAsync(NoteBlob(Owner, "style.md"), "# old");
        var store = Store();
        var current = Assert.Single(await store.ListAsync(Owner, Ct));

        // Act
        var replaced = await store.TryReplaceAsync(Owner, current, "# new", Ct);

        // Assert
        Assert.True(replaced);
        Assert.Equal("# new", await TextOfAsync(NoteBlob(Owner, "style.md")));
    }

    [Fact]
    public async Task TryReplaceAsync_WhenNoteChangedSinceList_ReturnsFalseAndKeepsNewerText()
    {
        // Arrange
        await PutAsync(NoteBlob(Owner, "style.md"), "# old");
        var store = Store();
        var current = Assert.Single(await store.ListAsync(Owner, Ct));
        await PutAsync(NoteBlob(Owner, "style.md"), "# by hand");

        // Act
        var replaced = await store.TryReplaceAsync(Owner, current, "# new", Ct);

        // Assert
        Assert.False(replaced);
        Assert.Equal("# by hand", await TextOfAsync(NoteBlob(Owner, "style.md")));
    }

    [Fact]
    public async Task TryDeleteAsync_WhenNoteIsUnchangedSinceList_DeletesIt()
    {
        // Arrange
        await PutAsync(NoteBlob(Owner, "style.md"), "# style");
        var store = Store();
        var current = Assert.Single(await store.ListAsync(Owner, Ct));

        // Act
        var deleted = await store.TryDeleteAsync(Owner, current, Ct);

        // Assert
        Assert.True(deleted);
        Assert.False(await NoteBlob(Owner, "style.md").ExistsAsync(Ct));
    }

    [Fact]
    public async Task TryDeleteAsync_WhenNoteChangedSinceList_ReturnsFalseAndKeepsIt()
    {
        // Arrange
        await PutAsync(NoteBlob(Owner, "style.md"), "# style");
        var store = Store();
        var current = Assert.Single(await store.ListAsync(Owner, Ct));
        await PutAsync(NoteBlob(Owner, "style.md"), "# by hand");

        // Act
        var deleted = await store.TryDeleteAsync(Owner, current, Ct);

        // Assert
        Assert.False(deleted);
        Assert.True(await NoteBlob(Owner, "style.md").ExistsAsync(Ct));
    }

    [Fact]
    public async Task LoadLegacyProfileAsync_WhenChatHasNone_ReturnsNull()
    {
        // Act
        var profile = await Store().LoadLegacyProfileAsync(Owner, Ct);

        // Assert
        Assert.Null(profile);
    }

    [Fact]
    public async Task TryDeleteLegacyProfileAsync_WhenProfileIsUnchangedSinceLoad_DeletesIt()
    {
        // Arrange
        await PutAsync(LegacyBlob, "старий профіль");
        var store = Store();
        var profile = await store.LoadLegacyProfileAsync(Owner, Ct);

        // Act
        var deleted = await store.TryDeleteLegacyProfileAsync(Owner, profile!, Ct);

        // Assert
        Assert.Equal("старий профіль", profile!.Text);
        Assert.True(deleted);
        Assert.False(await LegacyBlob.ExistsAsync(Ct));
    }

    [Fact]
    public async Task TryDeleteLegacyProfileAsync_WhenProfileChangedSinceLoad_ReturnsFalseAndKeepsIt()
    {
        // Arrange
        await PutAsync(LegacyBlob, "старий профіль");
        var store = Store();
        var profile = await store.LoadLegacyProfileAsync(Owner, Ct);
        await PutAsync(LegacyBlob, "змінений профіль");

        // Act
        var deleted = await store.TryDeleteLegacyProfileAsync(Owner, profile!, Ct);

        // Assert
        Assert.False(deleted);
        Assert.True(await LegacyBlob.ExistsAsync(Ct));
    }
}
