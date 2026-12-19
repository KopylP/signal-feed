using PostAgent.Alerts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Alerts;

public sealed class WatchAlertMessageTests
{
    [Fact]
    public void Format_WhenTopicOrPostHoldsHtml_EscapesIt()
    {
        // Arrange
        var post = PostFactory.Scored("w1");
        post.Topic = "<b>evil</b>";

        // Act
        var html = WatchAlertMessage.Format([new WatchHit(post, "<i>x</i>")]);

        // Assert
        Assert.DoesNotContain("<i>x</i>", html);
        Assert.DoesNotContain("<b>evil</b>", html);
        Assert.Contains("&lt;i&gt;x&lt;/i&gt;", html);
    }
}
