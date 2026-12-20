using PostAgent.Shared.Chat;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Chat;

public sealed class ChatStateStoreExtensionsTests
{
    private static readonly long Chat = TestChats.Owner;

    private readonly Mock<IChatStateStore> _store = new();

    // A stored conversation with a session; any digest, any handled update, any albums.
    private readonly ChatState _conversation = ChatStateFactory.Conversation();
    private readonly string _album = Any.String("album-");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ClearConversationAsync_WhenConversationHasSession_SavesItWithoutSession()
    {
        // Arrange
        _store.SetupConversation(Chat, _conversation);

        // Act
        var cleared = await _store.Object.ClearConversationAsync(Chat, Ct);

        // Assert
        Assert.True(cleared);
        var saved = Assert.Single(_store.Saves()).State;
        Assert.Null(saved.Session);
        Assert.Equal(_conversation.Report, saved.Report);
        Assert.Equal(_conversation.ProcessedUpdateIds, saved.ProcessedUpdateIds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClearConversationAsync_WhenThereIsNothingToClear_ReturnsTrueAndSavesNothing(bool conversationExists)
    {
        // Arrange
        _store.SetupConversation(Chat, conversationExists ? ChatStateFactory.Conversation(withSession: false) : null);

        // Act
        var cleared = await _store.Object.ClearConversationAsync(Chat, Ct);

        // Assert
        Assert.True(cleared);
        Assert.Empty(_store.Saves());
    }

    [Fact]
    public async Task ClearConversationAsync_WhenAnotherTurnSavesMeanwhile_ClearsReloadedConversation()
    {
        // Arrange
        var meanwhile = _conversation.WithProcessed(Any.Of<long>(), ChatStateFactory.Session());
        _store.SetupChangedMeanwhile(Chat, _conversation, meanwhile);

        // Act
        var cleared = await _store.Object.ClearConversationAsync(Chat, Ct);

        // Assert
        Assert.True(cleared);
        var saved = _store.Saves()[^1].State;
        Assert.Null(saved.Session);
        Assert.Equal(meanwhile.ProcessedUpdateIds, saved.ProcessedUpdateIds);
    }

    [Fact]
    public async Task ClearConversationAsync_WhenConversationKeepsChanging_ReturnsFalseAfterThreeAttempts()
    {
        // Arrange
        _store.SetupConversation(Chat, _conversation);
        _store.SetupSaveConflict(Chat);

        // Act
        var cleared = await _store.Object.ClearConversationAsync(Chat, Ct);

        // Assert
        Assert.False(cleared);
        Assert.Equal(3, _store.Saves().Count);
    }

    [Fact]
    public async Task TryClaimAlbumAsync_WhenAlbumIsNew_SavesItAndKeepsConversation()
    {
        // Arrange
        var earlier = Any.String("album-");
        var conversation = ChatStateFactory.Conversation(albums: earlier);
        _store.SetupConversation(Chat, conversation);

        // Act
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, _album, Ct);

        // Assert
        Assert.True(claimed);
        var saved = Assert.Single(_store.Saves()).State;
        Assert.Equal([earlier, _album], saved.AlbumIds);
        Assert.NotNull(saved.Session);
        Assert.Equal(conversation.ProcessedUpdateIds, saved.ProcessedUpdateIds);
    }

    [Fact]
    public async Task TryClaimAlbumAsync_WhenAlbumIsClaimed_ReturnsFalseAndSavesNothing()
    {
        // Arrange
        _store.SetupConversation(Chat, ChatStateFactory.Conversation(albums: _album));

        // Act
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, _album, Ct);

        // Assert
        Assert.False(claimed);
        Assert.Empty(_store.Saves());
    }

    [Fact]
    public async Task TryClaimAlbumAsync_WhenChatHasNoConversation_ReturnsFalse()
    {
        // Arrange
        _store.SetupConversation(Chat, null);

        // Act
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, _album, Ct);

        // Assert
        Assert.False(claimed);
        Assert.Empty(_store.Saves());
    }

    [Fact]
    public async Task TryClaimAlbumAsync_WhenParallelUpdateClaimsItMeanwhile_ReturnsFalse()
    {
        // Arrange
        _store.SetupChangedMeanwhile(Chat, _conversation, _conversation with { AlbumIds = [_album] });

        // Act
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, _album, Ct);

        // Assert
        Assert.False(claimed);
        Assert.Single(_store.Saves());
    }

    [Fact]
    public async Task TryClaimAlbumAsync_WhenConversationKeepsChanging_ReturnsFalseAfterThreeAttempts()
    {
        // Arrange
        _store.SetupConversation(Chat, _conversation);
        _store.SetupSaveConflict(Chat);

        // Act
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, _album, Ct);

        // Assert
        Assert.False(claimed);
        Assert.Equal(3, _store.Saves().Count);
    }
}
