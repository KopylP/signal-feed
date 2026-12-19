using PostAgent.Shared.Feedback;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Feedback;

public sealed class FeedbackLogTests
{
    private static FeedbackItem Item(string id, FeedbackVote vote = FeedbackVote.Up) => new(id, "src", "Тема", vote, TestClock.Now);

    [Fact]
    public void Add_WhenPostWasVotedOn_ReplacesOldVoteAtEnd()
    {
        // Act
        var log = FeedbackLog.Add([Item("a"), Item("b")], Item("a", FeedbackVote.Down));

        // Assert
        Assert.Equal([Item("b"), Item("a", FeedbackVote.Down)], log);
    }

    [Fact]
    public void Add_WhenLogIsFull_DropsOldestVote()
    {
        // Arrange
        var full = Enumerable.Range(0, FeedbackLog.MaxItems).Select(i => Item("p" + i)).ToList();

        // Act
        var log = FeedbackLog.Add(full, Item("new"));

        // Assert
        Assert.Equal(FeedbackLog.MaxItems, log.Count);
        Assert.Equal(("p1", "new"), (log[0].PostId, log[^1].PostId));
    }
}
