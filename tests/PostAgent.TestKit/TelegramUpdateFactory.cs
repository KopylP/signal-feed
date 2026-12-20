using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramChat = Telegram.Bot.Types.Chat;

namespace PostAgent.TestKit;

// Updates as the webhook receives them.
public static class TelegramUpdateFactory
{
    // When the reader wrote every message built here.
    public static readonly DateTimeOffset SentAt = TestClock.Now.AddMinutes(-5);

    // Ids a test does not name are any (ADR-0033): the owner's chat and a new update id.
    public static Update Text(string? text, long? chatId = null, ChatType type = ChatType.Private, int? updateId = null) =>
        new() { Id = updateId ?? AnyId(), Message = Message(text, chatId ?? TestChats.Owner, type) };

    // A photo of "bytes" bytes; its file id is "photo-{updateId}".
    public static Update Photo(string? caption, int? updateId = null, string? album = null, long bytes = 300_000)
    {
        var id = updateId ?? AnyId();
        var message = Message(null, TestChats.Owner, ChatType.Private);
        message.Caption = caption;
        message.MediaGroupId = album;
        message.Photo = [new PhotoSize { FileId = $"photo-{id}", FileUniqueId = $"u-{id}", Width = 1280, Height = 960, FileSize = bytes }];
        return new Update { Id = id, Message = message };
    }

    // A press of an inline button with this callback data, under message "messageId".
    public static Update Callback(string data, int? updateId = null, long? chatId = null, ChatType type = ChatType.Private, int? messageId = null)
    {
        var id = updateId ?? AnyId();
        return new()
        {
            Id = id,
            CallbackQuery = new CallbackQuery
            {
                Id = $"cb{id}",
                Data = data,
                Message = new Message { Id = messageId ?? Any.Of<int>(), Chat = new TelegramChat { Id = chatId ?? TestChats.Owner, Type = type } },
            },
        };
    }

    private static int AnyId() => Any.Of<int>();

    private static Message Message(string? text, long chatId, ChatType type) =>
        new() { Chat = new TelegramChat { Id = chatId, Type = type }, Text = text, Date = SentAt.UtcDateTime };
}
