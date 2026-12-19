using PostAgent.Shared.Chat;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Mocks;

public static class ChatStateStoreMock
{
    // The conversations started, per chat, in order.
    public static IReadOnlyList<(long ChatId, ReportSnapshot Report)> StartedConversations(this Mock<IChatStateStore> store) =>
        store.Invocations
            .Where(i => i.Method.Name == nameof(IChatStateStore.StartNewAsync))
            .Select(i => (i.Argument<long>(0), i.Argument<ReportSnapshot>(1)))
            .ToList();

    public static void SetupStartFailure(this Mock<IChatStateStore> store, Exception failure) =>
        store.Setup(s => s.StartNewAsync(It.IsAny<long>(), It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

    public static void RecordStartsIn(this Mock<IChatStateStore> store, CallOrder order) =>
        store.Setup(s => s.StartNewAsync(It.IsAny<long>(), It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("start conversation"))
            .Returns(Task.CompletedTask);

    // The chat's stored conversation (null: none); every save succeeds unless SetupSaveConflict says otherwise.
    public static void SetupConversation(this Mock<IChatStateStore> store, long chatId, ChatState? state)
    {
        store.Setup(s => s.LoadAsync(chatId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(state is null ? null : ChatStateFactory.Handle(state));
        store.Setup(s => s.TrySaveAsync(chatId, It.IsAny<ChatStateHandle>(), It.IsAny<ChatState>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    // The chat has no conversation until TryStartAsync creates "started".
    public static void SetupConversationStartedOnFirstQuestion(this Mock<IChatStateStore> store, long chatId, ChatState? started)
    {
        store.SetupSequence(s => s.LoadAsync(chatId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ChatStateHandle?)null)
            .ReturnsAsync(started is null ? null : ChatStateFactory.Handle(started));
        store.Setup(s => s.TryStartAsync(chatId, It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    // Each load returns the next of "states" (the last one repeats); the first save finds the conversation changed, later saves succeed.
    // Stands for another writer that saves between the first load and save.
    public static void SetupChangedMeanwhile(this Mock<IChatStateStore> store, long chatId, params ChatState?[] states)
    {
        var loads = store.SetupSequence(s => s.LoadAsync(chatId, It.IsAny<CancellationToken>()));
        foreach (var state in states)
        {
            loads = loads.ReturnsAsync(state is null ? null : ChatStateFactory.Handle(state));
        }

        store.SetupSequence(s => s.TrySaveAsync(chatId, It.IsAny<ChatStateHandle>(), It.IsAny<ChatState>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false)
            .ReturnsAsync(true);
    }

    // Every save finds the conversation changed since it was loaded.
    public static void SetupSaveConflict(this Mock<IChatStateStore> store, long chatId) =>
        store.Setup(s => s.TrySaveAsync(chatId, It.IsAny<ChatStateHandle>(), It.IsAny<ChatState>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

    // The states saved, per chat, in order.
    public static IReadOnlyList<(long ChatId, ChatState State)> Saves(this Mock<IChatStateStore> store) =>
        store.Invocations
            .Where(i => i.Method.Name == nameof(IChatStateStore.TrySaveAsync))
            .Select(i => (i.Argument<long>(0), i.Argument<ChatState>(2)))
            .ToList();
}
