using PostAgent.Shared.Settings;

namespace PostAgent.Tests.Shared.Settings;

public sealed class TextDiffHtmlTests
{
    private static List<string> Html(string before, string after) => [.. TextDiffHtml.Lines(LineDiff.Compare(before, after))];

    [Fact]
    public void A_reworded_line_is_one_line_with_the_removed_words_struck_and_the_added_ones_bold()
    {
        var lines = Html("intro\nKeep answers short and plain.", "intro\nKeep answers very short and plain.");

        Assert.Equal(["✏️ Keep answers <b>very </b>short and plain."], lines);
    }

    [Fact]
    public void A_replaced_word_shows_the_old_one_struck_before_the_new_one()
    {
        var lines = Html("Score links higher.", "Score outreach higher.");

        Assert.Equal(["✏️ Score <s>links</s><b>outreach</b> higher."], lines);
    }

    [Fact]
    public void A_line_that_is_rewritten_entirely_is_shown_whole_as_removed_and_added()
    {
        var lines = Html("Keep answers short.", "Use a friendly tone with examples.");

        Assert.Equal(["🔴 <s>Keep answers short.</s>", "🟢 <b>Use a friendly tone with examples.</b>"], lines);
    }

    [Theory]
    [InlineData("keep\ndrop <b>", "keep", "🔴 <s>drop &lt;b&gt;</s>")]
    [InlineData("keep", "keep\nnew & more", "🟢 <b>new &amp; more</b>")]
    [InlineData("keep", "keep\n", "🟢 <i>(порожній рядок)</i>")]
    public void A_line_only_removed_or_only_added_is_shown_whole_and_escaped(string before, string after, string expected)
    {
        Assert.Equal([expected], Html(before, after));
    }

    [Fact]
    public void Unchanged_lines_between_changes_are_one_gap()
    {
        var lines = Html("one\nsame\nsame\ntwo", "one!\nsame\nsame\ntwo!");

        Assert.Equal(["🔴 <s>one</s>", "🟢 <b>one!</b>", "…", "🔴 <s>two</s>", "🟢 <b>two!</b>"], lines);
    }

    [Fact]
    public void A_change_of_spaces_alone_is_named()
    {
        Assert.Equal(["✏️ - Score links higher <i>(змінено лише пробіли)</i>"], Html("  - Score links higher", "- Score links higher"));
    }

    [Fact]
    public void A_reworded_line_is_found_among_other_removed_lines()
    {
        var lines = Html("A first\nB second\nKeep answers short", "Keep answers very short");

        Assert.Equal(["🔴 <s>A first</s>", "🔴 <s>B second</s>", "✏️ Keep answers <b>very </b>short"], lines);
    }

    [Fact]
    public void Unchanged_lines_are_kept_as_context_when_asked()
    {
        var lines = TextDiffHtml.Lines(LineDiff.Compare("## Interests\nGoogle updates\nAds", "## Interests\nGoogle and Bing updates\nAds", keepSame: true));

        Assert.Equal(["## Interests", "✏️ Google <b>and Bing </b>updates", "Ads"], lines);
    }

    [Fact]
    public void A_cut_never_splits_an_emoji()
    {
        var lines = Html("keep", "keep\n" + new string('x', 599) + "😀" + "y");

        Assert.Equal(["🟢 <b>" + new string('x', 599) + "</b>", "🟢 <b>&#128512;y</b>"], lines);
    }

    [Fact]
    public void A_very_long_line_is_cut_into_pieces_that_keep_their_tags()
    {
        var lines = Html("keep", "keep\n" + new string('x', 1500));

        Assert.Equal(3, lines.Count);
        Assert.All(lines, l => Assert.Matches("^🟢 <b>x+</b>$", l));
    }
}
