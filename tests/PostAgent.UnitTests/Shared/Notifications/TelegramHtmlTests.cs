using PostAgent.Shared.Notifications;

namespace PostAgent.UnitTests.Shared.Notifications;

public sealed class TelegramHtmlTests
{
    [Theory]
    [InlineData("a < b && c > d", "a &lt; b &amp;&amp; c &gt; d")]
    [InlineData("<script>alert(1)</script>", "&lt;script&gt;alert(1)&lt;/script&gt;")]
    [InlineData("&lt;", "&amp;lt;")]
    [InlineData("звичайний текст", "звичайний текст")]
    [InlineData(null, "")]
    public void Escape_ForText_EscapesHtmlSpecialCharacters(string? input, string expected)
    {
        // Act
        var escaped = TelegramHtml.Escape(input);

        // Assert
        Assert.Equal(expected, escaped);
    }
}
