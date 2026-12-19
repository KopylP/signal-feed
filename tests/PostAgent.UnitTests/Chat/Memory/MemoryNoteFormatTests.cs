using PostAgent.Chat.Memory;

namespace PostAgent.UnitTests.Chat.Memory;

public sealed class MemoryNoteFormatTests
{
    private static readonly DateOnly Day = new(2026, 11, 27);

    private static MemoryNote Build(string title, string[] keywords, string[] facts)
    {
        Assert.True(MemoryNoteFormat.TryBuild(title, keywords, facts, Day, out var note, out var error), error);
        return note!;
    }

    private static string? Error(string title, string[] keywords, string[] facts)
    {
        Assert.False(MemoryNoteFormat.TryBuild(title, keywords, facts, Day, out _, out var error));
        return error;
    }

    [Fact]
    public void TryBuild_WhenValid_BuildsMarkdownNamedByDayAndKeywords()
    {
        // Act
        var note = Build("Робота і цілі", ["Work", "SEO"], ["Веде маркетплейс", "## Цілі", "Більше трафіку"]);

        // Assert
        Assert.Equivalent(
            new
            {
                FileName = "2026-11-27-work-seo.md",
                Text = "# Робота і цілі\nKeywords: Work, SEO\nUpdated: 2026-11-27\n\n- Веде маркетплейс\n## Цілі\n- Більше трафіку\n",
                Title = "Робота і цілі",
            },
            note);
    }

    [Fact]
    public void TryBuild_WhenKeywordsInAnyScript_MakesLowerCaseSlug()
    {
        // Act
        var note = Build("T", ["Маркетинг", "Google Core/Update!"], ["x"]);

        // Assert
        Assert.Equal("2026-11-27-маркетинг-google-core-update.md", note.FileName);
    }

    [Fact]
    public void TryBuild_WhenModelWritesItsOwnBulletsAndLineBreaks_NormalizesThem()
    {
        // Act
        var note = Build("T", ["k"], ["- one", "* two\n• three", "  ", "#"]);

        // Assert
        Assert.EndsWith("\n\n- one\n- two\n- three\n", note.Text);
    }

    [Fact]
    public void TryBuild_WhenOneLineTooMany_Refuses()
    {
        // Arrange
        var facts = Enumerable.Range(0, MemoryNoteFormat.MaxFactLines + 1).Select(i => $"fact {i}").ToArray();

        // Act
        var error = Error("T", ["k"], facts);

        // Assert
        Assert.StartsWith("Too many lines", error);
    }

    [Fact]
    public void TryBuild_WhenAtLineLimit_BuildsNoteOfMaxLines()
    {
        // Arrange
        var facts = Enumerable.Range(0, MemoryNoteFormat.MaxFactLines).Select(i => $"fact {i}").ToArray();

        // Act
        var note = Build("T", ["k"], facts);

        // Assert
        Assert.Equal(MemoryNoteFormat.MaxLines, note.Text.TrimEnd('\n').Split('\n').Length);
    }

    [Theory]
    [InlineData("", "k", "fact")]
    [InlineData("T", "", "fact")]
    [InlineData("T", "k", "")]
    [InlineData("T", "!!!", "fact")]
    public void TryBuild_WhenTitleKeywordsOrFactsMissing_Refuses(string title, string keyword, string fact)
    {
        // Act
        var error = Error(title, [keyword], [fact]);

        // Assert
        Assert.NotNull(error);
    }

    public static TheoryData<string, string[], string[]> TooLong => new()
    {
        { "T", ["a", "b", "c", "d", "e", "f"], ["x"] },
        { "T", ["k"], [new string('x', MemoryNoteFormat.MaxLineChars + 1)] },
        { new string('x', MemoryNoteFormat.MaxTitleChars + 1), ["k"], ["x"] },
    };

    [Theory]
    [MemberData(nameof(TooLong))]
    public void TryBuild_WhenTooManyKeywordsOrTooLongLine_Refuses(string title, string[] keywords, string[] facts)
    {
        // Act
        var error = Error(title, keywords, facts);

        // Assert
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("2026-11-27-work.md", true)]
    [InlineData("2026-11-27-WORK", true)]
    [InlineData(" 2026-11-27-work.md ", true)]
    [InlineData("2026-11-27-wor", false)]
    [InlineData(null, false)]
    public void SameName_WithOrWithoutExtension_MatchesNote(string? asked, bool same)
    {
        // Act
        var result = MemoryNoteFormat.SameName("2026-11-27-work.md", asked);

        // Assert
        Assert.Equal(same, result);
    }
}
