using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Mocks;

public static class OverridesStoreMock
{
    // The blob holds these overrides (null: no blob yet); every save wins, as with no other writer.
    public static void SetupStored(this Mock<IOverridesStore> store, SettingsOverrides? current)
    {
        store.Setup(s => s.LoadAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(current is null ? null : new OverridesHandle(current, "etag-1", Unreadable: false));
        store.Setup(s => s.TrySaveAsync(It.IsAny<OverridesHandle?>(), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    // The blob exists but cannot be parsed: the editor may only replace it (reset).
    public static void SetupUnreadable(this Mock<IOverridesStore> store)
    {
        store.Setup(s => s.LoadAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OverridesHandle(SettingsOverrides.Empty, "etag-1", Unreadable: true));
        store.Setup(s => s.TrySaveAsync(It.IsAny<OverridesHandle?>(), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    // Each load returns the next of "states" (the last one repeats); the first save finds the blob changed, later saves win.
    // Stands for another writer that saves between the first load and save.
    public static void SetupChangedMeanwhile(this Mock<IOverridesStore> store, params SettingsOverrides?[] states)
    {
        var loads = store.SetupSequence(s => s.LoadAsync(It.IsAny<CancellationToken>()));
        foreach (var state in states)
        {
            loads = loads.ReturnsAsync(state is null ? null : new OverridesHandle(state, "etag-1", Unreadable: false));
        }

        store.SetupSequence(s => s.TrySaveAsync(It.IsAny<OverridesHandle?>(), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false)
            .ReturnsAsync(true);
    }

    // Every save finds the blob changed since it was loaded.
    public static void SetupSaveConflict(this Mock<IOverridesStore> store) =>
        store.Setup(s => s.TrySaveAsync(It.IsAny<OverridesHandle?>(), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

    public static void SetupLoadFailure(this Mock<IOverridesStore> store, Exception failure) =>
        store.Setup(s => s.LoadAsync(It.IsAny<CancellationToken>())).ThrowsAsync(failure);

    public static void SetupSaveFailure(this Mock<IOverridesStore> store, Exception failure) =>
        store.Setup(s => s.TrySaveAsync(It.IsAny<OverridesHandle?>(), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

    // What each save tried to write, in order.
    public static IReadOnlyList<SettingsOverrides> Saved(this Mock<IOverridesStore> store) =>
        store.Invocations
            .Where(i => i.Method.Name == nameof(IOverridesStore.TrySaveAsync))
            .Select(i => i.Argument<SettingsOverrides>(1))
            .ToList();
}
