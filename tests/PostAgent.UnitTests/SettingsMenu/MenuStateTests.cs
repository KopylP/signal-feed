using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.TestKit.SettingsMenu;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.SettingsMenu;

public sealed class MenuStateTests
{
    private readonly Mock<IOverridesStore> _store = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static SettingsOverrides Handled(IEnumerable<long> ids) => SettingsOverrides.Empty with { HandledUpdateIds = ids.ToList() };

    private static PendingInput Question(long chatId) => new("AlertQuietHours", "set", 7, TestClock.Now.AddMinutes(10), chatId);

    [Fact]
    public async Task TryMarkHandledAsync_WhenIdIsNew_RecordsIt()
    {
        // Arrange
        _store.SetupStored(Handled([101]));

        // Act
        var marked = await SettingsMenuFactory.Menu(_store.Object).TryMarkHandledAsync(100, Ct);

        // Assert
        Assert.True(marked);
        Assert.Equal([101L, 100L], Assert.Single(_store.Saved()).HandledUpdateIds);
    }

    [Fact]
    public async Task TryMarkHandledAsync_WhenIdWasHandled_RefusesWithoutSaving()
    {
        // Arrange
        _store.SetupStored(Handled([10]));

        // Act
        var marked = await SettingsMenuFactory.Menu(_store.Object).TryMarkHandledAsync(10, Ct);

        // Assert
        Assert.False(marked);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task TryMarkHandledAsync_WhenThirtyIdsAreKept_DropsOldest()
    {
        // Arrange
        _store.SetupStored(Handled(Enumerable.Range(1, 30).Select(i => (long)i)));

        // Act
        await SettingsMenuFactory.Menu(_store.Object).TryMarkHandledAsync(31, Ct);

        // Assert
        Assert.Equal(Enumerable.Range(2, 30).Select(i => (long)i), Assert.Single(_store.Saved()).HandledUpdateIds);
    }

    [Fact]
    public async Task TryMarkHandledAsync_WhenBlobIsUnreadable_ReportsNotRecorded()
    {
        // Arrange
        _store.SetupUnreadable();

        // Act
        var marked = await SettingsMenuFactory.Menu(_store.Object).TryMarkHandledAsync(10, Ct);

        // Assert
        Assert.False(marked);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task ClearPendingAsync_WhenQuestionIsForThisChat_ClearsIt()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Pending = Question(TestChats.Owner) });

        // Act
        await SettingsMenuFactory.Menu(_store.Object).ClearPendingAsync(TestChats.Owner, Ct);

        // Assert
        Assert.Null(Assert.Single(_store.Saved()).Pending);
    }

    [Fact]
    public async Task ClearPendingAsync_WhenQuestionIsForAnotherChat_KeepsIt()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Pending = Question(43) });

        // Act
        await SettingsMenuFactory.Menu(_store.Object).ClearPendingAsync(TestChats.Owner, Ct);

        // Assert
        Assert.Empty(_store.Saved());
    }
}
