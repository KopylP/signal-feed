using System.Net;
using PostAgent.Chat.Answering;

namespace PostAgent.UnitTests.Chat.Answering;

public sealed class ChatReplyFormatterTests
{
    private const int TelegramLimit = 4096;

    [Fact]
    public void Split_WhenReplyHasHtml_EscapesIt()
    {
        // Act
        var parts = ChatReplyFormatter.Split("a < b & c");

        // Assert
        Assert.Equal(["a &lt; b &amp; c"], parts);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n ")]
    public void Split_WhenReplyIsEmpty_GivesNoParts(string text)
    {
        // Act
        var parts = ChatReplyFormatter.Split(text);

        // Assert
        Assert.Empty(parts);
    }

    [Fact]
    public void Split_WhenReplyIsShort_GivesOnePart()
    {
        // Act
        var parts = ChatReplyFormatter.Split("Коротка відповідь");

        // Assert
        Assert.Equal(["Коротка відповідь"], parts);
    }

    [Fact]
    public void Split_WhenLongReplyHasNoLineBreak_GivesPartsThatFitTelegram()
    {
        // Arrange
        var text = string.Concat(Enumerable.Repeat("слово", 2000)); // 10 000 characters, no spaces

        // Act
        var parts = ChatReplyFormatter.Split(text);

        // Assert
        Assert.True(parts.Count >= 3);
        Assert.All(parts, p => Assert.True(p.Length <= TelegramLimit, $"part of {p.Length} characters"));
        Assert.Equal(text, string.Concat(parts.Select(WebUtility.HtmlDecode)));
    }

    [Fact]
    public void Split_WhenEscapingMakesTextLonger_StillFitsAndNeverCutsEntity()
    {
        // Arrange
        var text = new string('"', 5000) + new string('&', 5000); // every character grows to 5 or 6

        // Act
        var parts = ChatReplyFormatter.Split(text);

        // Assert
        Assert.All(parts, p => Assert.True(p.Length <= TelegramLimit, $"part of {p.Length} characters"));
        Assert.All(parts, p => Assert.Equal(WebUtility.HtmlEncode(WebUtility.HtmlDecode(p)), p));
        Assert.Equal(text, string.Concat(parts.Select(WebUtility.HtmlDecode)));
    }

    [Fact]
    public void Split_WhenLongReplyHasParagraph_CutsAtIt()
    {
        // Arrange
        var first = new string('а', 3000);
        var second = new string('б', 3000);

        // Act
        var parts = ChatReplyFormatter.Split(first + "\n\n" + second);

        // Assert
        Assert.Equal([first, second], parts);
    }
}
