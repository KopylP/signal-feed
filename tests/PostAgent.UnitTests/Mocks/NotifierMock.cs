using PostAgent.Shared.Notifications;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Mocks;

public static class NotifierMock
{
    // The messages broadcast to every bound chat, in order.
    public static IReadOnlyList<string> Broadcasts(this Mock<ITelegramNotifier> notifier) =>
        notifier.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramNotifier.SendAsync))
            .Select(i => i.Argument<string>(0))
            .ToList();

    // The keyboards sent with broadcasts, in order.
    public static IReadOnlyList<InlineKeyboard> Keyboards(this Mock<ITelegramNotifier> notifier) =>
        notifier.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramNotifier.SendAsync) && i.Arguments.Count == 3)
            .Select(i => i.Argument<InlineKeyboard>(1))
            .ToList();

    // The messages sent to one chat, in order.
    public static IReadOnlyList<(long ChatId, string Html)> Replies(this Mock<ITelegramNotifier> notifier) =>
        notifier.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramNotifier.SendToAsync))
            .Select(i => (i.Argument<long>(0), i.Argument<string>(1)))
            .ToList();

    // The reply keyboard sent with each message to one chat, in order (null: the message had none).
    public static IReadOnlyList<ReplyKeyboard?> ReplyKeyboards(this Mock<ITelegramNotifier> notifier) =>
        notifier.Invocations
            .Where(i => i.Method.Name == nameof(ITelegramNotifier.SendToAsync))
            .Select(i => i.Arguments.Count == 4 ? i.Argument<ReplyKeyboard>(2) : null)
            .ToList();

    // Every message to one chat fails.
    public static void SetupReplyFailure(this Mock<ITelegramNotifier> notifier, Exception failure)
    {
        notifier.Setup(n => n.SendToAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        notifier.Setup(n => n.SendToAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<ReplyKeyboard>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
    }

    // The broadcast number "onCall" (1-based) fails; the others go through.
    public static void SetupBroadcastFailure(this Mock<ITelegramNotifier> notifier, Exception failure, int onCall = 1)
    {
        var calls = 0;
        notifier.Setup(n => n.SendAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(() => ++calls == onCall ? Task.FromException(failure) : Task.CompletedTask);
    }

    public static void RecordBroadcastsIn(this Mock<ITelegramNotifier> notifier, CallOrder order) =>
        notifier.Setup(n => n.SendAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("send"))
            .Returns(Task.CompletedTask);
}
