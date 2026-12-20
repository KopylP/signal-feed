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
        var request = new ChatRequest(Any.Of<int>(), Any.String("Розкажи про пункт "), Any.String(), TestChats.Owner);

        // Act
        var parsed = ChatRequest.Parse(request.ToMessage());

        // Assert
        Assert.Equal(request, parsed);
    }

    [Fact]
    public void Parse_WhenRequestCarriesTimeReaderWrote_KeepsIt()
    {
        // Arrange
        var sent = TestClock.Now.AddMinutes(-Any.Int(0, 60 * 24));
        var request = new ChatRequest(Any.Of<int>(), Any.String("питання"), Any.String(), TestChats.Owner, sent);

        // Act
        var parsed = ChatRequest.Parse(request.ToMessage());

        // Assert
        Assert.Equal(sent, parsed?.SentAt);
    }

    [Fact]
    public void Parse_WhenRequestCarriesImage_KeepsIt()
    {
        // Arrange
        var image = new QuestionImage(Any.String("file-"), Any.OneOf("image/png", "image/jpeg", "image/webp"));
        var request = new ChatRequest(Any.Of<int>(), Any.String("що тут?"), Any.String(), TestChats.Owner, null, image);

        // Act
        var parsed = ChatRequest.Parse(request.ToMessage());

        // Assert
        Assert.Equal(image, parsed?.Image);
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
