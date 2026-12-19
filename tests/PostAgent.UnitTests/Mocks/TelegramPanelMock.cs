using PostAgent.Shared.Notifications;

namespace PostAgent.UnitTests.Mocks;

public static class TelegramPanelMock
{
    // The new messages, in order.
    public static IReadOnlyList<(long ChatId, string Html, InlineKeyboard Keyboard)> Sent(this Mock<ITelegramPanel> panel) =>
        panel.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramPanel.SendAsync))
            .Select(i => ((long)i.Arguments[0], (string)i.Arguments[1], (InlineKeyboard)i.Arguments[2]))
            .ToList();

    // The messages edited in place, in order.
    public static IReadOnlyList<(long ChatId, int MessageId, string Html, InlineKeyboard Keyboard)> Edited(this Mock<ITelegramPanel> panel) =>
        panel.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramPanel.EditAsync))
            .Select(i => ((long)i.Arguments[0], (int)i.Arguments[1], (string)i.Arguments[2], (InlineKeyboard)i.Arguments[3]))
            .ToList();

    // The ids of the button presses answered, in order.
    public static IReadOnlyList<string> AnsweredCallbacks(this Mock<ITelegramPanel> panel) =>
        panel.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramPanel.AnswerCallbackAsync))
            .Select(i => (string)i.Arguments[0])
            .ToList();

    // The message is gone or too old to edit.
    public static void SetupEditFailure(this Mock<ITelegramPanel> panel, Exception failure) =>
        panel.Setup(p => p.EditAsync(It.IsAny<long>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<InlineKeyboard>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
}
