using PostAgent.Collecting;

namespace PostAgent.UnitTests.Collecting;

public sealed class CollectionFailureMessageTests
{
    [Fact]
    public void Format_Always_StartsWithWarningAndEscapesEachFailure()
    {
        // Act
        var html = CollectionFailureMessage.Format(["@news: <boom> & more", "@chat: timeout"]);

        // Assert
        Assert.StartsWith("⚠️", html);
        Assert.Contains("@news: &lt;boom&gt; &amp; more", html);
        Assert.Contains("@chat: timeout", html);
    }

    [Fact]
    public void Format_WhenThereAreMoreThanTenFailures_ShowsFirstTenAndCountsRest()
    {
        // Arrange
        var failures = Enumerable.Range(1, 15).Select(i => $"@src{i}: error").ToList();

        // Act
        var html = CollectionFailureMessage.Format(failures);

        // Assert
        Assert.Contains("@src10: error", html);
        Assert.DoesNotContain("@src11: error", html);
        Assert.Contains("…і ще 5", html);
    }

    [Fact]
    public void RemovalKeyboard_Always_OffersOneButtonPerSourceWithMenuCallbackData()
    {
        // Act
        var keyboard = CollectionFailureMessage.RemovalKeyboard(["fresh_one", "fresh_two"]);

        // Assert
        var buttons = keyboard.Rows.SelectMany(row => row).ToList();
        Assert.Equal(["sd:fresh_one", "sd:fresh_two"], buttons.Select(b => b.Data));
        Assert.Contains("@fresh_one", buttons[0].Text);
    }

    [Fact]
    public void RemovalKeyboard_WhenThereAreNoSources_HasNoRows()
    {
        // Act
        var keyboard = CollectionFailureMessage.RemovalKeyboard([]);

        // Assert
        Assert.Empty(keyboard.Rows);
    }
}
