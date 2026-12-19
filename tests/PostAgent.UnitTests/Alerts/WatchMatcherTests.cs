using PostAgent.Alerts;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Alerts;

public sealed class WatchMatcherTests
{
    private static PostEntity PostWith(string text, string? topic = null)
    {
        var post = PostFactory.Scored("p", text: text);
        post.Topic = topic;
        return post;
    }

    [Theory]
    [InlineData("Google rolled out the March core update today", "google core update", true)]
    [InlineData("UPDATE: Google CORE news", "google core update", true)]
    [InlineData("Google updated its core systems", "google core update", true)]
    [InlineData("Google Ads quality score update rolled out", "google core update", false)]
    [InlineData("A hardcore Google update", "google core update", false)]
    [InlineData("Оновлення алгоритму Google", "оновлен google", true)]
    [InlineData("Google rolled out a spam update", "google core update", false)]
    [InlineData("nothing here", "google", false)]
    public void Matches_Always_NeedsEveryWordOfPhraseInAnyOrderAndCase(string text, string phrase, bool expected)
    {
        // Act
        var matches = WatchMatcher.Matches(PostWith(text), phrase);

        // Assert
        Assert.Equal(expected, matches);
    }

    [Fact]
    public void Matches_WhenModelTopicHoldsPhrase_ReturnsTrue()
    {
        // Arrange
        var post = PostWith("A long text about indexing.", topic: "Google core update");

        // Act
        var matches = WatchMatcher.Matches(post, "google core update");

        // Assert
        Assert.True(matches);
    }

    [Theory]
    [InlineData("AI Overviews hurt clicks", true)]
    [InlineData("He said overviews are fine", false)]
    [InlineData("(AI) overviews", true)]
    [InlineData("ШІ і ai-пошук, overviews", true)]
    public void Matches_WhenPhraseHasShortWord_NeedsItToStandAlone(string text, bool expected)
    {
        // Act
        var matches = WatchMatcher.Matches(PostWith(text), "ai overviews");

        // Assert
        Assert.Equal(expected, matches);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Matches_WhenPhraseIsEmpty_ReturnsFalse(string phrase)
    {
        // Act
        var matches = WatchMatcher.Matches(PostWith("anything"), phrase);

        // Assert
        Assert.False(matches);
    }

    [Fact]
    public void Matches_WhenPhraseHasRegexCharacters_TakesThemLiterally()
    {
        // Act
        var matches = WatchMatcher.Matches(PostWith("c plus plus"), "c++ (a|b)");

        // Assert
        Assert.False(matches);
    }
}
