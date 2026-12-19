using PostAgent.Shared.Chat;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Chat;

public sealed class ChatStateStoreExtensionsTests
{
    private const long Chat = TestChats.Owner;

    private readonly Mock<IChatStateStore> _store = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ClearConversationAsync_WhenConversationHasSession_SavesItWithoutSession()
    {
        // Arrange
        _store.SetupConversation(Chat, ChatStateFactory.Conversation("r1"));

        // Act
        var cleared = await _store.Object.ClearConversationAsync(Chat, Ct);

        // Assert
        Assert.True(cleared);
        var saved = Assert.Single(_store.Saves()).State;
        Assert.Null(saved.Session);
        Assert.Equal("r1", saved.Report.ReportId);
        Assert.Equal([7L], saved.ProcessedUpdateIds);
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
        var meanwhile = ChatStateFactory.Conversation().WithProcessed(8, ChatStateFactory.Session());
        _store.SetupChangedMeanwhile(Chat, ChatStateFactory.Conversation(), meanwhile);

        // Act
        var cleared = await _store.Object.ClearConversationAsync(Chat, Ct);

        // Assert
        Assert.True(cleared);
        var saved = _store.Saves()[^1].State;
        Assert.Null(saved.Session);
        Assert.Equal([7L, 8L], saved.ProcessedUpdateIds);
    }

    [Fact]
    public async Task ClearConversationAsync_WhenConversationKeepsChanging_ReturnsFalseAfterThreeAttempts()
    {
        // Arrange
        _store.SetupConversation(Chat, ChatStateFactory.Conversation());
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
        _store.SetupConversation(Chat, ChatStateFactory.Conversation(albums: "album-1"));

        // Act
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, "album-2", Ct);

        // Assert
        Assert.True(claimed);
        var saved = Assert.Single(_store.Saves()).State;
        Assert.Equal(["album-1", "album-2"], saved.AlbumIds);
        Assert.NotNull(saved.Session);
        Assert.Equal([7L], saved.ProcessedUpdateIds);
    }

    [Fact]
    public async Task TryClaimAlbumAsync_WhenAlbumIsClaimed_ReturnsFalseAndSavesNothing()
    {
        // Arrange
        _store.SetupConversation(Chat, ChatStateFactory.Conversation(albums: "album-1"));

        // Act
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, "album-1", Ct);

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
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, "album-1", Ct);

        // Assert
        Assert.False(claimed);
        Assert.Empty(_store.Saves());
    }

    [Fact]
    public async Task TryClaimAlbumAsync_WhenParallelUpdateClaimsItMeanwhile_ReturnsFalse()
    {
        // Arrange
        _store.SetupChangedMeanwhile(Chat, ChatStateFactory.Conversation(), ChatStateFactory.Conversation(albums: "album-1"));

        // Act
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, "album-1", Ct);

        // Assert
        Assert.False(claimed);
        Assert.Single(_store.Saves());
    }

    [Fact]
    public async Task TryClaimAlbumAsync_WhenConversationKeepsChanging_ReturnsFalseAfterThreeAttempts()
    {
        // Arrange
        _store.SetupConversation(Chat, ChatStateFactory.Conversation());
        _store.SetupSaveConflict(Chat);

        // Act
        var claimed = await _store.Object.TryClaimAlbumAsync(Chat, "album-1", Ct);

        // Assert
        Assert.False(claimed);
        Assert.Equal(3, _store.Saves().Count);
    }
}
