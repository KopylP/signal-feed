using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Chat.Memory;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Chat.Memory;

public sealed class ReaderMemoryTests
{
    private static readonly long Owner = TestChats.Owner;

    private static readonly string[] FullMemory =
        Enumerable.Range(0, MemoryNoteFormat.MaxNotes).Select(i => $"2026-11-0{i % 9 + 1}-n{i}.md").ToArray();

    private readonly Mock<IReaderMemoryStore> _store = new();
    private readonly ReaderMemory _memory;

    public ReaderMemoryTests() =>
        _memory = new ReaderMemory(_store.Object, EffectiveOptionsFactory.From(OptionsFactory.Default()).Object, new FakeTimeProvider(TestClock.Now),
            NullLogger<ReaderMemory>.Instance);

    private Task<MemoryEdit> RememberAsync(string? note, string title, string[] keywords, params string[] facts) =>
        _memory.RememberAsync(Owner, note, title, keywords, facts, TestContext.Current.CancellationToken);

    [Fact]
    public async Task RememberAsync_WhenNewNote_CreatesItUnderTodayAndTellsReader()
    {
        // Arrange
        _store.SetupNotes(Owner);

        // Act
        var edit = await RememberAsync(null, "Робота", ["work"], "Веде маркетплейс");

        // Assert
        Assert.Equal("🧠 Запам'ятав: «Робота»", edit.Notice);
        var created = Assert.Single(_store.Created());
        Assert.Equal("2026-11-24-work.md", created.FileName);
        Assert.Contains("- Веде маркетплейс", created.Text);
    }

    [Fact]
    public async Task RememberAsync_WhenNoteIsInvalid_RefusesWithoutWriting()
    {
        // Arrange
        _store.SetupNotes(Owner);

        // Act
        var edit = await RememberAsync(null, "", ["work"], "x");

        // Assert
        Assert.False(edit.Changed);
        Assert.StartsWith("Not saved: ", edit.Answer);
        _store.VerifyNothingWritten();
    }

    [Fact]
    public async Task RememberAsync_WhenMemoryIsFull_RefusesNewNote()
    {
        // Arrange
        _store.SetupNotes(Owner, FullMemory);

        // Act
        var edit = await RememberAsync("", "Ще одна", ["more"], "x");

        // Assert
        Assert.False(edit.Changed);
        Assert.Contains("memory is full", edit.Answer);
        _store.VerifyNothingWritten();
    }

    [Fact]
    public async Task RememberAsync_WhenMemoryIsFull_StillUpdatesNote()
    {
        // Arrange
        _store.SetupNotes(Owner, FullMemory);

        // Act
        var edit = await RememberAsync("2026-11-01-n0.md", "N0", ["n0"], "updated");

        // Assert
        Assert.True(edit.Changed);
    }

    [Fact]
    public async Task RememberAsync_WhenUpdateGetsNewName_CreatesNewNoteBeforeDeletingOld()
    {
        // Arrange
        var old = Assert.Single(_store.SetupNotes(Owner, "2026-11-01-work.md"));
        var order = new CallOrder();
        _store.Setup(s => s.TryCreateAsync(Owner, It.IsAny<MemoryNote>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("create")).ReturnsAsync(true);
        _store.Setup(s => s.TryDeleteAsync(Owner, old, It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("delete old")).ReturnsAsync(true);

        // Act
        var edit = await RememberAsync("2026-11-01-work", "Робота", ["work", "seo"], "Нове");

        // Assert
        Assert.Equal("🧠 Оновив нотатку: «Робота»", edit.Notice);
        Assert.Equal("2026-11-24-work-seo.md", Assert.Single(_store.Created()).FileName);
        Assert.Equal(["create", "delete old"], order.Calls);
    }

    [Fact]
    public async Task RememberAsync_WhenOldNoteCannotBeDeleted_KeepsBothAndReportsUpdate()
    {
        // Arrange
        _store.SetupNotes(Owner, "2026-11-01-work.md");
        _store.Setup(s => s.TryDeleteAsync(Owner, It.IsAny<StoredMemoryNote>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        var edit = await RememberAsync("2026-11-01-work.md", "Робота", ["work"], "Нове");

        // Assert
        Assert.True(edit.Changed);
        Assert.Single(_store.Created());
    }

    [Fact]
    public async Task RememberAsync_WhenTodaysNoteKeepsKeywords_ReplacesItInPlace()
    {
        // Arrange
        var current = Assert.Single(_store.SetupNotes(Owner, "2026-11-24-work.md"));

        // Act
        var edit = await RememberAsync("2026-11-24-work.md", "Робота", ["work"], "Нове");

        // Assert
        Assert.True(edit.Changed);
        _store.Verify(s => s.TryReplaceAsync(Owner, current, It.Is<string>(t => t.Contains("- Нове")), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Empty(_store.Created());
        _store.Verify(s => s.TryDeleteAsync(It.IsAny<long>(), It.IsAny<StoredMemoryNote>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RememberAsync_WhenNewNoteTakesNameOfAnother_SendsModelBackToUpdateIt()
    {
        // Arrange
        _store.SetupNotes(Owner, "2026-11-24-work.md");

        // Act
        var edit = await RememberAsync(null, "Робота", ["work"], "Нове");

        // Assert
        Assert.False(edit.Changed);
        Assert.Contains("note=2026-11-24-work.md", edit.Answer);
        _store.VerifyNothingWritten();
    }

    [Fact]
    public async Task RememberAsync_WhenNoteIsUnknown_NeitherUpdatesNorCreates()
    {
        // Arrange
        _store.SetupNotes(Owner);

        // Act
        var edit = await RememberAsync("2026-01-01-made-up.md", "T", ["k"], "x");

        // Assert
        Assert.False(edit.Changed);
        _store.VerifyNothingWritten();
    }

    [Fact]
    public async Task RememberAsync_WhenReplaceLosesRace_IsNotToldAsDone()
    {
        // Arrange
        _store.SetupNotes(Owner, "2026-11-24-work.md");
        _store.Setup(s => s.TryReplaceAsync(Owner, It.IsAny<StoredMemoryNote>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        var edit = await RememberAsync("2026-11-24-work.md", "Робота", ["work"], "Нове");

        // Assert
        Assert.False(edit.Changed);
    }

    [Fact]
    public async Task RememberAsync_WhenCreateLosesRace_IsNotToldAsDone()
    {
        // Arrange
        _store.SetupNotes(Owner);
        _store.Setup(s => s.TryCreateAsync(Owner, It.IsAny<MemoryNote>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        var edit = await RememberAsync(null, "Робота", ["work"], "Нове");

        // Assert
        Assert.False(edit.Changed);
    }

    [Fact]
    public async Task ForgetAsync_WhenNoteExists_DeletesItAndTellsTitle()
    {
        // Arrange
        var stored = new StoredMemoryNote(new MemoryNote("2026-11-01-work.md", "# Робота\nKeywords: work\n"), "1");
        _store.Setup(s => s.ListAsync(Owner, It.IsAny<CancellationToken>())).ReturnsAsync([stored]);
        _store.Setup(s => s.TryDeleteAsync(Owner, stored, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        var edit = await _memory.ForgetAsync(Owner, "2026-11-01-work.md", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("🧠 Забув: «Робота»", edit.Notice);
        _store.Verify(s => s.TryDeleteAsync(Owner, stored, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ForgetAsync_WhenNoteBelongsToAnotherChat_DeletesNothing()
    {
        // Arrange
        _store.SetupNotes(Owner, "2026-11-01-work.md");
        _store.SetupNotes(77);

        // Act
        var edit = await _memory.ForgetAsync(77, "2026-11-01-work.md", TestContext.Current.CancellationToken);

        // Assert
        Assert.False(edit.Changed);
        _store.VerifyNothingWritten();
    }

    [Fact]
    public async Task ListAsync_WhenOnlyLegacyProfile_MovesItIntoFirstNote()
    {
        // Arrange
        var profile = new LegacyProfile("I run a catalog.\n\nI like numbers.", new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero), "p1");
        var moved = new MemoryNote("2026-11-20-about-me.md", "# Про мене\nKeywords: about-me\nUpdated: 2026-11-20\n\n- I run a catalog.\n- I like numbers.\n");
        _store.SetupSequence(s => s.ListAsync(Owner, It.IsAny<CancellationToken>()))
            .ReturnsAsync([])
            .ReturnsAsync([new StoredMemoryNote(moved, "1")]);
        _store.Setup(s => s.LoadLegacyProfileAsync(Owner, It.IsAny<CancellationToken>())).ReturnsAsync(profile);

        // Act
        var notes = await _memory.ListAsync(Owner, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(moved, Assert.Single(notes).Note);
        _store.Verify(s => s.TryCreateAsync(Owner, moved, It.IsAny<CancellationToken>()), Times.Once);
        _store.Verify(s => s.TryDeleteLegacyProfileAsync(Owner, profile, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ListAsync_WhenMemoryHasNotes_LeavesLegacyProfileAlone()
    {
        // Arrange
        _store.SetupNotes(Owner, "2026-11-24-work.md");

        // Act
        var notes = await _memory.ListAsync(Owner, TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(notes);
        _store.Verify(s => s.LoadLegacyProfileAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ListAsync_WhenProfileMoveFails_ReturnsEmptyMemory()
    {
        // Arrange
        _store.SetupNotes(Owner);
        _store.Setup(s => s.LoadLegacyProfileAsync(Owner, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("storage down"));

        // Act
        var notes = await _memory.ListAsync(Owner, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(notes);
        _store.VerifyNothingWritten();
    }
}
