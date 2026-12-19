using PostAgent.Chat.Intake;
using Telegram.Bot.Types;

namespace PostAgent.UnitTests.Chat.Intake;

public sealed class ImageAttachmentTests
{
    private const long Mb = 1024 * 1024;

    private static PhotoSize Size(string id, int width, long? bytes) => new() { FileId = id, FileUniqueId = id, Width = width, Height = width, FileSize = bytes };

    private static Message Photo(params PhotoSize[] sizes) => new() { Photo = sizes };

    private static Message File(string? mimeType, long? bytes) =>
        new() { Document = new Document { FileId = "doc", FileUniqueId = "doc", MimeType = mimeType, FileSize = bytes } };

    [Fact]
    public void Of_WhenPhotoHasSeveralSizes_TakesLargest()
    {
        // Act
        var picked = ImageAttachment.Of(Photo(Size("s", 90, 2_000), Size("m", 320, 30_000), Size("l", 1280, 400_000)));

        // Assert
        Assert.Equal(new AttachedImage(ImageStatus.Attached, new QuestionImage("l", "image/jpeg")), picked);
    }

    [Fact]
    public void Of_WhenLargestPhotoSizeIsOver5Mb_TakesLargestThatFits()
    {
        // Act
        var picked = ImageAttachment.Of(Photo(Size("m", 1280, 4 * Mb), Size("l", 2560, 6 * Mb)));

        // Assert
        Assert.Equal("m", picked.Image?.FileId);
    }

    [Fact]
    public void Of_WhenNoPhotoSizeIsUnder5Mb_ReturnsTooLarge()
    {
        // Act
        var picked = ImageAttachment.Of(Photo(Size("l", 2560, 6 * Mb)));

        // Assert
        Assert.Equal(ImageStatus.TooLarge, picked.Status);
    }

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    [InlineData("image/webp")]
    public void Of_WhenFileIsImageModelReads_TakesItWithItsType(string mimeType)
    {
        // Act
        var picked = ImageAttachment.Of(File(mimeType, 100_000));

        // Assert
        Assert.Equal(new AttachedImage(ImageStatus.Attached, new QuestionImage("doc", mimeType)), picked);
    }

    [Fact]
    public void Of_WhenImageFileIsOver5Mb_ReturnsTooLarge()
    {
        // Act
        var picked = ImageAttachment.Of(File("image/png", (5 * Mb) + 1));

        // Assert
        Assert.Equal(ImageStatus.TooLarge, picked.Status);
    }

    [Theory]
    [InlineData("image/heic")]
    [InlineData("image/gif")]
    public void Of_WhenImageFormatIsOther_ReturnsUnsupported(string mimeType)
    {
        // Act
        var picked = ImageAttachment.Of(File(mimeType, 100_000));

        // Assert
        Assert.Equal(ImageStatus.Unsupported, picked.Status);
    }

    [Theory]
    [InlineData("application/pdf")]
    [InlineData(null)]
    public void Of_WhenFileIsNotImage_ReturnsNone(string? mimeType)
    {
        // Act
        var picked = ImageAttachment.Of(File(mimeType, 100_000));

        // Assert
        Assert.Equal(AttachedImage.None, picked);
    }

    [Fact]
    public void Of_WhenMessageIsText_ReturnsNone()
    {
        // Act
        var picked = ImageAttachment.Of(new Message { Text = "питання" });

        // Assert
        Assert.Equal(AttachedImage.None, picked);
    }

    [Fact]
    public void Of_WhenTextRepliesToPhoto_TakesPhotoRepliedTo()
    {
        // Arrange
        var message = new Message { Text = "що на графіку?", ReplyToMessage = Photo(Size("chart", 1280, 300_000)) };

        // Act
        var picked = ImageAttachment.Of(message);

        // Assert
        Assert.Equal("chart", picked.Image?.FileId);
    }

    [Fact]
    public void Of_WhenReplyHasNoWords_LeavesPhotoRepliedTo()
    {
        // Arrange: a sticker sent as a reply to a photo is not a question about that photo
        var message = new Message { Sticker = new Sticker { FileId = "s", FileUniqueId = "s" }, ReplyToMessage = Photo(Size("chart", 1280, 300_000)) };

        // Act
        var picked = ImageAttachment.Of(message);

        // Assert
        Assert.Equal(AttachedImage.None, picked);
    }

    [Fact]
    public void Of_WhenMessageHasOwnPhotoAndRepliesToAnother_TakesOwn()
    {
        // Arrange
        var message = Photo(Size("own", 1280, 300_000));
        message.ReplyToMessage = Photo(Size("other", 1280, 300_000));

        // Act
        var picked = ImageAttachment.Of(message);

        // Assert
        Assert.Equal("own", picked.Image?.FileId);
    }

    [Fact]
    public void Of_WhenImageRepliedToIsTooLarge_LeavesItOutWithoutRefusing()
    {
        // Arrange: the reader's own attachment is answered or refused; the message replied to is only context for their text
        var message = new Message { Text = "а це?", ReplyToMessage = File("image/png", 6 * Mb) };

        // Act
        var picked = ImageAttachment.Of(message);

        // Assert
        Assert.Equal(AttachedImage.None, picked);
    }
}
