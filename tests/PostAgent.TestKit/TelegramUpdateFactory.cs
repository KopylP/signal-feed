using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramChat = Telegram.Bot.Types.Chat;

namespace PostAgent.TestKit;

// Updates as the webhook receives them.
public static class TelegramUpdateFactory
{
    public static Update Text(string? text, long chatId = TestChats.Owner, ChatType type = ChatType.Private) =>
        new() { Id = 1, Message = new Message { Chat = new TelegramChat { Id = chatId, Type = type }, Text = text } };
}
