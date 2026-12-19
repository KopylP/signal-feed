using PostAgent.Chat.Intake;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Chat.Intake;

public sealed class ChatRequestTests
{
    private const string WithoutTimeOrImage = """{"updateId":1,"text":"q","reportId":"r","chatId":5}""";

    [Fact]
    public void Parse_WhenMessageWasMadeByToMessage_ReturnsSameRequest()
    {
        // Arrange
        var request = new ChatRequest(123, "Розкажи про пункт 3", "20261125070000", TestChats.Owner);

        // Act
        var parsed = ChatRequest.Parse(request.ToMessage());

        // Assert
        Assert.Equal(request, parsed);
    }

    [Fact]
    public void Parse_WhenRequestCarriesTimeReaderWrote_KeepsIt()
    {
        // Arrange
        var sent = new DateTimeOffset(2026, 11, 25, 7, 30, 0, TimeSpan.Zero);
        var request = new ChatRequest(123, "питання", "r1", TestChats.Owner, sent);

        // Act
        var parsed = ChatRequest.Parse(request.ToMessage());

        // Assert
        Assert.Equal(sent, parsed?.SentAt);
    }

    [Fact]
    public void Parse_WhenRequestCarriesImage_KeepsIt()
    {
        // Arrange
        var request = new ChatRequest(123, "що тут?", "r1", TestChats.Owner, null, new QuestionImage("file-1", "image/png"));

        // Act
        var parsed = ChatRequest.Parse(request.ToMessage());

        // Assert
        Assert.Equal(new QuestionImage("file-1", "image/png"), parsed?.Image);
    }

    [Fact]
    public void Parse_WhenMessageHasNoTimeOrImage_ReturnsRequestWithoutThem()
    {
        // Act
        var parsed = ChatRequest.Parse(WithoutTimeOrImage);

        // Assert
        Assert.NotNull(parsed);
        Assert.Null(parsed.SentAt);
        Assert.Null(parsed.Image);
    }

    [Theory]
    [InlineData("""{"updateId":1,"text":"q","reportId":"r","chatId":5,"image":{"mediaType":"image/png"}}""")]
    [InlineData("""{"updateId":1,"text":"q","reportId":"r","chatId":5,"image":{"fileId":"f"}}""")]
    public void Parse_WhenImageIsIncomplete_ReturnsNull(string message)
    {
        // Act
        var parsed = ChatRequest.Parse(message);

        // Assert
        Assert.Null(parsed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"updateId":1}""")]
    [InlineData("""{"text":"питання","reportId":"r1"}""")]
    [InlineData("""{"updateId":1,"text":"питання","reportId":"r1"}""")]
    public void Parse_WhenMessageIsMalformedOrHasNoChat_ReturnsNull(string message)
    {
        // Act
        var parsed = ChatRequest.Parse(message);

        // Assert
        Assert.Null(parsed);
    }
}
