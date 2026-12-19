using PostAgent.Alerts;

namespace PostAgent.UnitTests.Alerts;

public sealed class AlertRequestTests
{
    [Fact]
    public void Parse_WhenMessageWasMadeByToMessage_ReturnsSameRequest()
    {
        // Arrange
        var request = new AlertRequest(AlertKind.Topic, [new AlertedPost("20261124", "w1", "ai")]);

        // Act
        var parsed = AlertRequest.Parse(request.ToMessage());

        // Assert
        Assert.NotNull(parsed);
        Assert.Equal(AlertKind.Topic, parsed.Kind);
        Assert.Equal(request.Posts, parsed.Posts);
    }
}
