using PostAgent.Digest;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Digest;

public sealed class DigestRequestTests
{
    [Fact]
    public void Parse_WhenMessageCameFromToMessage_ReturnsSameRequest()
    {
        // Arrange
        var request = new DigestRequest(TestChats.Owner, TestClock.Now.AddHours(-6), TestClock.Now);

        // Act
        var parsed = DigestRequest.Parse(request.ToMessage());

        // Assert
        Assert.Equal(request, parsed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"chatId\":0,\"since\":\"2026-11-24T02:00:00+00:00\",\"until\":\"2026-11-24T08:00:00+00:00\"}")]
    [InlineData("{\"chatId\":1,\"since\":\"2026-11-24T08:00:00+00:00\",\"until\":\"2026-11-24T02:00:00+00:00\"}")]
    public void Parse_WhenMessageIsNotCompleteRequest_ReturnsNull(string message)
    {
        // Act
        var parsed = DigestRequest.Parse(message);

        // Assert
        Assert.Null(parsed);
    }
}
