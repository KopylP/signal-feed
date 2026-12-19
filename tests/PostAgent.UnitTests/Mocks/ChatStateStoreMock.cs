using PostAgent.Shared.Chat;

namespace PostAgent.UnitTests.Mocks;

public static class ChatStateStoreMock
{
    // The conversations started, per chat, in order.
    public static IReadOnlyList<(long ChatId, ReportSnapshot Report)> StartedConversations(this Mock<IChatStateStore> store) =>
        store.Invocations
            .Where(i => i.Method.Name == nameof(IChatStateStore.StartNewAsync))
            .Select(i => ((long)i.Arguments[0], (ReportSnapshot)i.Arguments[1]))
            .ToList();

    public static void SetupStartFailure(this Mock<IChatStateStore> store, Exception failure) =>
        store.Setup(s => s.StartNewAsync(It.IsAny<long>(), It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

    public static void RecordStartsIn(this Mock<IChatStateStore> store, CallOrder order) =>
        store.Setup(s => s.StartNewAsync(It.IsAny<long>(), It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("start conversation"))
            .Returns(Task.CompletedTask);
}
