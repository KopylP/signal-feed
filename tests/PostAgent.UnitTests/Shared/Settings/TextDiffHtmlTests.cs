using PostAgent.Shared.Settings;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class TextDiffHtmlTests
{
    private static List<string> Html(string before, string after) => [.. TextDiffHtml.Lines(LineDiff.Compare(before, after))];

    [Fact]
    public void Lines_WhenWordsAreAdded_ShowsOneLineWithAddedWordsBold()
    {
        // Act
        var lines = Html("intro\nKeep answers short and plain.", "intro\nKeep answers very short and plain.");

        // Assert
        Assert.Equal(["✏️ Keep answers <b>very </b>short and plain."], lines);
    }

    [Fact]
    public void Lines_WhenWordIsReplaced_ShowsOldOneStruckBeforeNewOne()
    {
        // Act
        var lines = Html("Score links higher.", "Score outreach higher.");

        // Assert
        Assert.Equal(["✏️ Score <s>links</s><b>outreach</b> higher."], lines);
    }

    [Fact]
    public void Lines_WhenLineIsRewrittenEntirely_ShowsItWholeAsRemovedAndAdded()
    {
        // Act
        var lines = Html("Keep answers short.", "Use a friendly tone with examples.");

        // Assert
        Assert.Equal(["🔴 <s>Keep answers short.</s>", "🟢 <b>Use a friendly tone with examples.</b>"], lines);
    }

    [Theory]
    [InlineData("keep\ndrop <b>", "keep", "🔴 <s>drop &lt;b&gt;</s>")]
    [InlineData("keep", "keep\nnew & more", "🟢 <b>new &amp; more</b>")]
    [InlineData("keep", "keep\n", "🟢 <i>(порожній рядок)</i>")]
    public void Lines_WhenLineIsOnlyRemovedOrOnlyAdded_ShowsItWholeAndEscaped(string before, string after, string expected)
    {
        // Act
        var lines = Html(before, after);

        // Assert
        Assert.Equal([expected], lines);
    }

    [Fact]
    public void Lines_WhenUnchangedLinesSeparateChanges_ShowsThemAsOneGap()
    {
        // Act
        var lines = Html("one\nsame\nsame\ntwo", "one!\nsame\nsame\ntwo!");

        // Assert
        Assert.Equal(["🔴 <s>one</s>", "🟢 <b>one!</b>", "…", "🔴 <s>two</s>", "🟢 <b>two!</b>"], lines);
    }

    [Fact]
    public void Lines_WhenOnlySpacesChanged_SaysSo()
    {
        // Act
        var lines = Html("  - Score links higher", "- Score links higher");

        // Assert
        Assert.Equal(["✏️ - Score links higher <i>(змінено лише пробіли)</i>"], lines);
    }

    [Fact]
    public void Lines_WhenRewordedLineFollowsRemovedLines_FindsIt()
    {
        // Act
        var lines = Html("A first\nB second\nKeep answers short", "Keep answers very short");

        // Assert
        Assert.Equal(["🔴 <s>A first</s>", "🔴 <s>B second</s>", "✏️ Keep answers <b>very </b>short"], lines);
    }

    [Fact]
    public void Lines_WhenComparedKeepingSameLines_ShowsThemAsContext()
    {
        // Arrange
        var changes = LineDiff.Compare("## Interests\nGoogle updates\nAds", "## Interests\nGoogle and Bing updates\nAds", keepSame: true);

        // Act
        var lines = TextDiffHtml.Lines(changes);

        // Assert
        Assert.Equal(["## Interests", "✏️ Google <b>and Bing </b>updates", "Ads"], lines);
    }

    [Fact]
    public void Lines_WhenLongLineIsCutAtEmoji_KeepsEmojiWhole()
    {
        // Act
        var lines = Html("keep", "keep\n" + new string('x', 599) + "😀" + "y");

        // Assert
        Assert.Equal(["🟢 <b>" + new string('x', 599) + "</b>", "🟢 <b>&#128512;y</b>"], lines);
    }

    [Fact]
    public void Lines_WhenLineIsVeryLong_CutsItIntoPiecesThatKeepTheirTags()
    {
        // Act
        var lines = Html("keep", "keep\n" + new string('x', 1500));

        // Assert
        Assert.Equal(3, lines.Count);
        Assert.All(lines, l => Assert.Matches("^🟢 <b>x+</b>$", l));
    }
}
