using PostAgent.Chat.Agent;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Mocks;

public static class ChatDraftsMock
{
    // Every draft sent (also one whose send failed), in order.
    public static IReadOnlyList<(long ChatId, long DraftId, string Text)> Sent(this Mock<IChatDrafts> drafts) =>
        drafts.Invocations
            .Where(i => i.Method.Name == nameof(IChatDrafts.SendAsync))
            .Select(i => (i.Argument<long>(0), i.Argument<long>(1), i.Argument<string>(2)))
            .ToList();

    public static IReadOnlyList<string> SentTexts(this Mock<IChatDrafts> drafts) => drafts.Sent().Select(s => s.Text).ToList();

    // The first send fails; later ones would go through.
    public static void SetupFirstSendFailure(this Mock<IChatDrafts> drafts, Exception failure) =>
        drafts.SetupSequence(d => d.SendAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure)
            .Returns(Task.CompletedTask)
            .Returns(Task.CompletedTask);
}
