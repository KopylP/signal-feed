using PostAgent.Shared.Chat;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Shared.Chat;

public sealed class ChatStateTests
{
    [Fact]
    public void WithAlbum_WhenTenAlbumsAreKept_ForgetsOldest()
    {
        // Arrange
        var state = Enumerable.Range(1, 10).Aggregate(ChatStateFactory.Conversation(), (s, i) => s.WithAlbum($"a{i}"));

        // Act
        var next = state.WithAlbum("a11");

        // Assert
        Assert.Equal(10, next.AlbumIds.Count);
        Assert.False(next.HasAlbum("a1"));
        Assert.True(next.HasAlbum("a11"));
    }

    [Fact]
    public void WithProcessed_WhenTwentyIdsAreKept_AppendsIdAndForgetsOldest()
    {
        // Arrange
        var state = new ChatState(ChatStateFactory.Report(), [.. Enumerable.Range(1, 20).Select(i => (long)i)], null);

        // Act
        var next = state.WithProcessed(21, ChatStateFactory.Session());

        // Assert
        Assert.Equal(20, next.ProcessedUpdateIds.Count);
        Assert.Equal(2L, next.ProcessedUpdateIds[0]);
        Assert.Equal(21L, next.ProcessedUpdateIds[^1]);
    }

    [Fact]
    public void WithProcessed_WhenCalled_StoresSessionAndLeavesOriginalUnchanged()
    {
        // Arrange
        var state = ChatStateFactory.Conversation(withSession: false);
        var handled = state.ProcessedUpdateIds.Single();
        var updateId = Any.Except(handled);

        // Act
        var next = state.WithProcessed(updateId, ChatStateFactory.Session("""{"a":1}"""));

        // Assert
        Assert.Null(state.Session);
        Assert.Equal([handled], state.ProcessedUpdateIds);
        Assert.Equal([handled, updateId], next.ProcessedUpdateIds);
        Assert.Equal("""{"a":1}""", next.Session?.GetRawText());
    }

    [Fact]
    public void WithProcessed_WhenAlbumsWereAnswered_KeepsThem()
    {
        // Arrange
        var album = Any.String("album-");
        var state = ChatStateFactory.Conversation(albums: album);

        // Act
        var next = state.WithProcessed(Any.Of<long>(), ChatStateFactory.Session());

        // Assert
        Assert.True(next.HasAlbum(album));
    }

    [Fact]
    public void WithoutSession_WhenCalled_DropsSessionAndKeepsDigestIdsAndAlbums()
    {
        // Arrange
        var album = Any.String("album-");
        var state = ChatStateFactory.Conversation(albums: album);

        // Act
        var next = state.WithoutSession();

        // Assert
        Assert.Null(next.Session);
        Assert.Equal(state.Report, next.Report);
        Assert.Equal(state.ProcessedUpdateIds, next.ProcessedUpdateIds);
        Assert.True(next.HasAlbum(album));
    }
}
