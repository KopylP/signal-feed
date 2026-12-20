using PostAgent.Alerts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Alerts;

public sealed class AlertMessageTests
{
    [Fact]
    public void Format_WhenPostIsBundle_ShowsMessageCountInsteadOfAuthor()
    {
        // Arrange
        var messages = Any.Int(2, 1000);
        var post = PostFactory.FromGroup(messages: messages);
        post.Author = Any.String("author");

        // Act
        var html = AlertMessage.Format([post]);

        // Assert
        Assert.Contains($"@{post.Source} · {messages} повідомлень", html);
        Assert.DoesNotContain(post.Author, html);
    }

    [Fact]
    public void Format_Always_StartsWithSirenAndShowsTopicAndLink()
    {
        // Arrange
        var post = PostFactory.FromGroup();

        // Act
        var html = AlertMessage.Format([post]);

        // Assert
        Assert.StartsWith("🚨", html);
        Assert.Contains($"<b>{post.Topic}</b>", html);
        Assert.Contains($"<a href=\"{post.Url}\">Читати</a>", html);
    }
}
