using PostAgent.Shared.Settings;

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

    public static void SetupLoadFailure(this Mock<IOverridesStore> store, Exception failure) =>
        store.Setup(s => s.LoadAsync(It.IsAny<CancellationToken>())).ThrowsAsync(failure);

    public static void SetupSaveFailure(this Mock<IOverridesStore> store, Exception failure) =>
        store.Setup(s => s.TrySaveAsync(It.IsAny<OverridesHandle?>(), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

    // What each save tried to write, in order.
    public static IReadOnlyList<SettingsOverrides> Saved(this Mock<IOverridesStore> store) =>
        store.Invocations
            .Where(i => i.Method.Name == nameof(IOverridesStore.TrySaveAsync))
            .Select(i => (SettingsOverrides)i.Arguments[1])
            .ToList();
}
