using PostAgent.Alerts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Alerts;

public sealed class AlertRequestTests
{
    [Fact]
    public void Parse_WhenMessageWasMadeByToMessage_ReturnsSameRequest()
    {
        // Arrange
        var request = new AlertRequest(Any.Of<AlertKind>(), [new AlertedPost(Any.String("partition"), Any.String("row"), Any.String("topic"))]);

        // Act
        var parsed = AlertRequest.Parse(request.ToMessage());

        // Assert
        Assert.NotNull(parsed);
        Assert.Equal(request.Kind, parsed.Kind);
        Assert.Equal(request.Posts, parsed.Posts);
    }
}
