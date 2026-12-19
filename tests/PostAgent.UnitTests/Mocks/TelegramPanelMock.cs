using PostAgent.Shared.Notifications;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Mocks;

public static class TelegramPanelMock
{
    // The new messages, in order.
    public static IReadOnlyList<(long ChatId, string Html, InlineKeyboard Keyboard)> Sent(this Mock<ITelegramPanel> panel) =>
        panel.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramPanel.SendAsync))
            .Select(i => (i.Argument<long>(0), i.Argument<string>(1), i.Argument<InlineKeyboard>(2)))
            .ToList();

    // The messages edited in place, in order.
    public static IReadOnlyList<(long ChatId, int MessageId, string Html, InlineKeyboard Keyboard)> Edited(this Mock<ITelegramPanel> panel) =>
        panel.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramPanel.EditAsync))
            .Select(i => (i.Argument<long>(0), i.Argument<int>(1), i.Argument<string>(2), i.Argument<InlineKeyboard>(3)))
            .ToList();

    // The ids of the button presses answered, in order.
    public static IReadOnlyList<string> AnsweredCallbacks(this Mock<ITelegramPanel> panel) =>
        panel.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramPanel.AnswerCallbackAsync))
            .Select(i => i.Argument<string>(0))
            .ToList();

    // The message is gone or too old to edit.
    public static void SetupEditFailure(this Mock<ITelegramPanel> panel, Exception failure) =>
        panel.Setup(p => p.EditAsync(It.IsAny<long>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<InlineKeyboard>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
}
