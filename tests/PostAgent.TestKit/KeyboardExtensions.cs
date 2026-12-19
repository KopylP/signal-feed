using PostAgent.Shared.Notifications;

namespace PostAgent.TestKit;

public static class KeyboardExtensions
{
    // The callback data of every button, row by row.
    public static IReadOnlyList<string> ButtonData(this InlineKeyboard keyboard) =>
        keyboard.Rows.SelectMany(row => row).Select(button => button.Data).ToList();
}
