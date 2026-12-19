using System.Text.Json;
using PostAgent.Shared.Feedback;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Feedback;

public sealed class FeedbackJsonTests
{
    [Theory]
    [InlineData("not json")]
    [InlineData("{\"a\":1}")]
    [InlineData("[null]")]
    public void Parse_WhenFileIsDamaged_ReturnsNoVotes(string json)
    {
        // Act
        var votes = FeedbackJson.Parse(json);

        // Assert
        Assert.Empty(votes);
    }

    [Fact]
    public void Parse_WhenSomeItemsAreDamaged_KeepsTheWholeOnes()
    {
        // Arrange
        var good = new FeedbackItem("a", "src", "Тема", FeedbackVote.Down, TestClock.Now);
        var withoutTopic = "{\"postId\":\"x\",\"source\":\"s\",\"vote\":1,\"at\":\"2026-11-24T08:00:00+00:00\"}";
        var json = $"[null,{withoutTopic},{JsonSerializer.Serialize(good, FeedbackJson.Options)}]";

        // Act
        var votes = FeedbackJson.Parse(json);

        // Assert
        Assert.Equal([good], votes);
    }
}
