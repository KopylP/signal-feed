using PostAgent.Shared.Notifications;

namespace PostAgent.UnitTests.Shared.Notifications;

public sealed class ReplyKeyboardTests
{
    [Fact]
    public void Of_WhenChoicesAreShort_PutsTwoToRow()
    {
        // Act
        var keyboard = ReplyKeyboard.Of(["@one", "@two", "@three"]);

        // Assert
        Assert.Equal([["@one", "@two"], ["@three"]], keyboard.Rows.Select(r => r.ToList()).ToList());
    }

    [Fact]
    public void Of_WhenOneChoiceIsLong_PutsEveryChoiceOnItsOwnRow()
    {
        // Arrange
        var longChoice = new string('a', ReplyKeyboard.ShortOptionChars + 1);

        // Act
        var keyboard = ReplyKeyboard.Of(["@one", longChoice]);

        // Assert
        Assert.Equal([["@one"], [longChoice]], keyboard.Rows.Select(r => r.ToList()).ToList());
    }
}
