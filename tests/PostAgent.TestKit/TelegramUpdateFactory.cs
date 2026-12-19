using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramChat = Telegram.Bot.Types.Chat;

namespace PostAgent.TestKit;

// Updates as the webhook receives them.
public static class TelegramUpdateFactory
{
    // When the reader wrote every message built here.
    public static readonly DateTimeOffset SentAt = TestClock.Now.AddMinutes(-5);

    public static Update Text(string? text, long chatId = TestChats.Owner, ChatType type = ChatType.Private, int updateId = 1) =>
        new() { Id = updateId, Message = Message(text, chatId, type) };

    // A photo of "bytes" bytes; its file id is "photo-{updateId}".
    public static Update Photo(string? caption, int updateId = 1, string? album = null, long bytes = 300_000)
    {
        var message = Message(null, TestChats.Owner, ChatType.Private);
        message.Caption = caption;
        message.MediaGroupId = album;
        message.Photo = [new PhotoSize { FileId = $"photo-{updateId}", FileUniqueId = $"u-{updateId}", Width = 1280, Height = 960, FileSize = bytes }];
        return new Update { Id = updateId, Message = message };
    }

    // A press of an inline button with this callback data, under message "messageId".
    public static Update Callback(string data, int updateId = 1, long chatId = TestChats.Owner, ChatType type = ChatType.Private, int messageId = 7) =>
        new()
        {
            Id = updateId,
            CallbackQuery = new CallbackQuery { Id = $"cb{updateId}", Data = data, Message = new Message { Id = messageId, Chat = new TelegramChat { Id = chatId, Type = type } } },
        };

    private static Message Message(string? text, long chatId, ChatType type) =>
        new() { Chat = new TelegramChat { Id = chatId, Type = type }, Text = text, Date = SentAt.UtcDateTime };
}
