using PostAgent.Chat.Intake;
using Telegram.Bot.Types;

namespace PostAgent.Tests.Chat.Intake;

public sealed class ImageAttachmentTests
{
    private const long Mb = 1024 * 1024;

    private static PhotoSize Size(string id, int width, long? bytes) => new() { FileId = id, FileUniqueId = id, Width = width, Height = width, FileSize = bytes };

    private static Message Photo(params PhotoSize[] sizes) => new() { Photo = sizes };

    private static Message File(string? mimeType, long? bytes) => new() { Document = new Document { FileId = "doc", FileUniqueId = "doc", MimeType = mimeType, FileSize = bytes } };

    [Fact]
    public void The_largest_photo_size_is_taken()
    {
        var picked = ImageAttachment.Of(Photo(Size("s", 90, 2_000), Size("m", 320, 30_000), Size("l", 1280, 400_000)));

        Assert.Equal(new AttachedImage(ImageStatus.Attached, new QuestionImage("l", "image/jpeg")), picked);
    }

    [Fact]
    public void A_photo_size_over_5_mb_gives_way_to_the_largest_that_fits()
    {
        var picked = ImageAttachment.Of(Photo(Size("m", 1280, 4 * Mb), Size("l", 2560, 6 * Mb)));

        Assert.Equal("m", picked.Image?.FileId);
    }

    [Fact]
    public void A_photo_with_no_size_under_5_mb_is_too_large()
    {
        Assert.Equal(ImageStatus.TooLarge, ImageAttachment.Of(Photo(Size("l", 2560, 6 * Mb))).Status);
    }

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    [InlineData("image/webp")]
    public void An_image_file_the_model_reads_is_taken_with_its_type(string mimeType)
    {
        Assert.Equal(new AttachedImage(ImageStatus.Attached, new QuestionImage("doc", mimeType)), ImageAttachment.Of(File(mimeType, 100_000)));
    }

    [Fact]
    public void An_image_file_over_5_mb_is_too_large()
    {
        Assert.Equal(ImageStatus.TooLarge, ImageAttachment.Of(File("image/png", (5 * Mb) + 1)).Status);
    }

    [Theory]
    [InlineData("image/heic")]
    [InlineData("image/gif")]
    public void Another_image_format_is_unsupported(string mimeType)
    {
        Assert.Equal(ImageStatus.Unsupported, ImageAttachment.Of(File(mimeType, 100_000)).Status);
    }

    [Theory]
    [InlineData("application/pdf")]
    [InlineData(null)]
    public void A_file_that_is_not_an_image_is_no_image(string? mimeType)
    {
        Assert.Equal(AttachedImage.None, ImageAttachment.Of(File(mimeType, 100_000)));
    }

    [Fact]
    public void A_text_message_has_no_image()
    {
        Assert.Equal(AttachedImage.None, ImageAttachment.Of(new Message { Text = "питання" }));
    }

    [Fact]
    public void The_photo_of_the_message_replied_to_is_taken_when_the_message_has_none()
    {
        var message = new Message { Text = "що на графіку?", ReplyToMessage = Photo(Size("chart", 1280, 300_000)) };

        Assert.Equal("chart", ImageAttachment.Of(message).Image?.FileId);
    }

    [Fact]
    public void A_reply_without_words_does_not_take_the_photo_replied_to()
    {
        // A sticker sent as a reply to a photo is not a question about that photo.
        var message = new Message { Sticker = new Sticker { FileId = "s", FileUniqueId = "s" }, ReplyToMessage = Photo(Size("chart", 1280, 300_000)) };

        Assert.Equal(AttachedImage.None, ImageAttachment.Of(message));
    }

    [Fact]
    public void The_own_photo_wins_over_the_one_replied_to()
    {
        var message = Photo(Size("own", 1280, 300_000));
        message.ReplyToMessage = Photo(Size("other", 1280, 300_000));

        Assert.Equal("own", ImageAttachment.Of(message).Image?.FileId);
    }

    [Fact]
    public void A_too_large_image_replied_to_is_left_out_and_not_refused()
    {
        // The reader's own attachment is answered or refused; the message replied to is only context for their text.
        var message = new Message { Text = "а це?", ReplyToMessage = File("image/png", 6 * Mb) };

        Assert.Equal(AttachedImage.None, ImageAttachment.Of(message));
    }
}
