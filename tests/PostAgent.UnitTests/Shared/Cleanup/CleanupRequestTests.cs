using PostAgent.Shared.Cleanup;

namespace PostAgent.UnitTests.Shared.Cleanup;

public sealed class CleanupRequestTests
{
    [Fact]
    public void Parse_OfToMessage_ReturnsSameRequestAndDay()
    {
        // Arrange
        var request = CleanupRequest.For(new DateOnly(2026, 11, 23));

        // Act
        var parsed = CleanupRequest.Parse(request.ToMessage());

        // Assert
        Assert.Equal(request, parsed);
        Assert.Equal(new DateOnly(2026, 11, 23), parsed?.Day);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"summarizedThrough\":\"yesterday\"}")]
    [InlineData("{\"summarizedThrough\":null}")]
    public void Parse_WhenMessageIsNotCompleteRequest_ReturnsNull(string message)
    {
        // Act
        var parsed = CleanupRequest.Parse(message);

        // Assert
        Assert.Null(parsed);
    }
}
