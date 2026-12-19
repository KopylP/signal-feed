using PostAgent.Shared.Chat;
using PostAgent.Shared.Posts;

namespace PostAgent.UnitTests.Shared.Chat;

public sealed class ChatPostIdTests
{
    [Fact]
    public void Format_ForPost_JoinsPartitionAndRow()
    {
        // Act
        var id = ChatPostId.Format(new PostRef("2026-11-25", "news_42"));

        // Assert
        Assert.Equal("2026-11-25/news_42", id);
    }

    [Fact]
    public void TryParse_WhenIdWasFormatted_ReturnsSamePost()
    {
        // Arrange
        var post = new PostRef("2026-11-25", "news_42-45");

        // Act
        var parsed = ChatPostId.TryParse(ChatPostId.Format(post), out var back);

        // Assert
        Assert.True(parsed);
        Assert.Equal(post, back);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("a/b/c")]
    [InlineData("/b")]
    [InlineData("a/")]
    public void TryParse_WhenIdIsMalformed_ReturnsFalse(string id)
    {
        // Act
        var parsed = ChatPostId.TryParse(id, out _);

        // Assert
        Assert.False(parsed);
    }
}
