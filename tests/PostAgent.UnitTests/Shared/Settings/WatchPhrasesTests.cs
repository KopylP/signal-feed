using PostAgent.Shared.Settings;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class WatchPhrasesTests
{
    [Theory]
    [InlineData("google core update", "google core update")]
    [InlineData("  Google   CORE\tupdate  ", "Google CORE update")]
    [InlineData("a;b", "a b")]
    [InlineData("<b>x</b>", "b x b")]
    [InlineData("line\nbreak", "line break")]
    public void Normalize_WhenTextHasExtraSpacesOrSeparators_ReturnsOneCleanLine(string text, string expected)
    {
        // Act
        var phrase = WatchPhrases.Normalize(text);

        // Assert
        Assert.Equal(expected, phrase);
    }

    [Theory]
    [InlineData("\"google core update\"", "google core update")]
    [InlineData("google, core update?", "google core update")]
    [InlineData("(march) core-update!", "march core-update")]
    [InlineData("C# and c++", "C# and c++")]
    [InlineData("«оновлення google»", "оновлення google")]
    [InlineData("go\u200bogle core\u00ADupdate \u202Eevil", "google coreupdate evil")]
    public void Normalize_WhenTextHasMarksOrInvisibleCharacters_DropsThemAroundWordsOnly(string text, string expected)
    {
        // Act
        var phrase = WatchPhrases.Normalize(text);

        // Assert
        Assert.Equal(expected, phrase);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(";;;")]
    public void Normalize_WhenNothingIsLeft_ReturnsNull(string? text)
    {
        // Act
        var phrase = WatchPhrases.Normalize(text);

        // Assert
        Assert.Null(phrase);
    }

    [Fact]
    public void Normalize_WhenPhraseIsOverLimit_ReturnsNull()
    {
        // Act
        var phrase = WatchPhrases.Normalize(new string('a', WatchPhrases.MaxChars + 1));

        // Assert
        Assert.Null(phrase);
    }

    [Fact]
    public void Parse_WhenSettingHasRepeatsAndTooManyPhrases_SplitsCleansDeduplicatesAndCaps()
    {
        // Arrange
        var setting = "google core update; AI overviews ;google core update;;" + string.Join(';', Enumerable.Range(1, 40).Select(i => "topic" + i));

        // Act
        var phrases = WatchPhrases.Parse(setting);

        // Assert
        Assert.Equal(WatchPhrases.MaxCount, phrases.Count);
        Assert.Equal(["google core update", "AI overviews", "topic1"], phrases.Take(3));
    }

    [Fact]
    public void Parse_WhenGivenJoinedList_ReturnsSameList()
    {
        // Arrange
        string[] phrases = ["google core update", "ai overviews"];

        // Act
        var parsed = WatchPhrases.Parse(WatchPhrases.Join(phrases));

        // Assert
        Assert.Equal(phrases, parsed);
    }
}
