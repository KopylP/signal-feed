using PostAgent.Alerts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Alerts;

public sealed class AlertMessageTests
{
    [Fact]
    public void Format_WhenPostIsBundle_ShowsMessageCountInsteadOfAuthor()
    {
        // Arrange
        var post = PostFactory.FromGroup("a", messages: 23);
        post.Author = "ann";

        // Act
        var html = AlertMessage.Format([post]);

        // Assert
        Assert.Contains("@chat · 23 повідомлень", html);
        Assert.DoesNotContain("ann", html);
    }

    [Fact]
    public void Format_Always_StartsWithSirenAndShowsTopicAndLink()
    {
        // Act
        var html = AlertMessage.Format([PostFactory.FromGroup("a", source: "src")]);

        // Assert
        Assert.StartsWith("🚨", html);
        Assert.Contains("<b>Тема</b>", html);
        Assert.Contains("<a href=\"https://t.me/src/1\">Читати</a>", html);
    }
}
