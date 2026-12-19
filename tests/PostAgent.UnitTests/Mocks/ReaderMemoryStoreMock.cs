using PostAgent.Chat.Memory;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Mocks;

public static class ReaderMemoryStoreMock
{
    // The chat's notes, each "# {file name}" with ETag "1"; every create, replace and delete succeeds.
    public static IReadOnlyList<StoredMemoryNote> SetupNotes(this Mock<IReaderMemoryStore> store, long chatId, params string[] fileNames)
    {
        var notes = fileNames.Select(f => new StoredMemoryNote(new MemoryNote(f, $"# {f}\n"), "1")).ToList();
        store.Setup(s => s.ListAsync(chatId, It.IsAny<CancellationToken>())).ReturnsAsync(notes);
        store.Setup(s => s.TryCreateAsync(chatId, It.IsAny<MemoryNote>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        store.Setup(s => s.TryReplaceAsync(chatId, It.IsAny<StoredMemoryNote>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        store.Setup(s => s.TryDeleteAsync(chatId, It.IsAny<StoredMemoryNote>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        return notes;
    }

    // The notes created, in order.
    public static IReadOnlyList<MemoryNote> Created(this Mock<IReaderMemoryStore> store) =>
        store.Invocations
            .Where(i => i.Method.Name == nameof(IReaderMemoryStore.TryCreateAsync))
            .Select(i => i.Argument<MemoryNote>(1))
            .ToList();

    public static void VerifyNothingWritten(this Mock<IReaderMemoryStore> store)
    {
        store.Verify(s => s.TryCreateAsync(It.IsAny<long>(), It.IsAny<MemoryNote>(), It.IsAny<CancellationToken>()), Times.Never);
        store.Verify(s => s.TryReplaceAsync(It.IsAny<long>(), It.IsAny<StoredMemoryNote>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        store.Verify(s => s.TryDeleteAsync(It.IsAny<long>(), It.IsAny<StoredMemoryNote>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
