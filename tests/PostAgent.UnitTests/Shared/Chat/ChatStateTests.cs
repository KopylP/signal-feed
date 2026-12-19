using PostAgent.Shared.Chat;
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

        // Act
        var next = state.WithProcessed(8, ChatStateFactory.Session("""{"a":1}"""));

        // Assert
        Assert.Null(state.Session);
        Assert.Equal([7L], state.ProcessedUpdateIds);
        Assert.Equal([7L, 8L], next.ProcessedUpdateIds);
        Assert.Equal("""{"a":1}""", next.Session?.GetRawText());
    }

    [Fact]
    public void WithProcessed_WhenAlbumsWereAnswered_KeepsThem()
    {
        // Arrange
        var state = ChatStateFactory.Conversation(albums: "album-1");

        // Act
        var next = state.WithProcessed(8, ChatStateFactory.Session());

        // Assert
        Assert.True(next.HasAlbum("album-1"));
    }

    [Fact]
    public void WithoutSession_WhenCalled_DropsSessionAndKeepsDigestIdsAndAlbums()
    {
        // Arrange
        var state = ChatStateFactory.Conversation("r1", albums: "album-1");

        // Act
        var next = state.WithoutSession();

        // Assert
        Assert.Null(next.Session);
        Assert.Equal("r1", next.Report.ReportId);
        Assert.Equal([7L], next.ProcessedUpdateIds);
        Assert.True(next.HasAlbum("album-1"));
    }
}
