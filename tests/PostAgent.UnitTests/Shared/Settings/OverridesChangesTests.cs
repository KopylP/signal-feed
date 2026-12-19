using Microsoft.Extensions.Options;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Settings;

// The pure part of a settings change: no store, no retries (those are in SettingsEditorTests).
public sealed class OverridesChangesTests
{
    private static readonly OverridesChanges Changes = new(Options.Create(OptionsFactory.Valid()), PromptsFactory.Library);

    [Fact]
    public void Apply_WhenChangeChangesNothing_ReturnsSameInstance()
    {
        // Arrange
        var current = SettingsOverrides.Empty;

        // Act
        var updated = Changes.Apply(current, new SettingChange(SettingChangeKind.AddSource, "news"), out var error);

        // Assert
        Assert.Null(error);
        Assert.Same(current, updated);
    }

    [Fact]
    public void Apply_WhenFirstSourceIsAdded_StartsFromAppSettingList()
    {
        // Act
        var updated = Changes.Apply(SettingsOverrides.Empty, new SettingChange(SettingChangeKind.AddSource, "fresh"), out _);

        // Assert
        Assert.Equal([new SourceEntry("news", true), new SourceEntry("chat", true), new SourceEntry("fresh", false)], updated.Sources);
    }

    [Fact]
    public void Apply_WhenSettingIsUnknown_ReturnsErrorAndSameInstance()
    {
        // Arrange
        var current = SettingsOverrides.Empty;

        // Act
        var updated = Changes.Apply(current, new SettingChange(SettingChangeKind.Set, "NoSuchKey", "1"), out var error);

        // Assert
        Assert.NotNull(error);
        Assert.Same(current, updated);
    }

    [Fact]
    public void TryApplyAll_WhenOneStepIsBad_RefusesWholePlan()
    {
        // Arrange
        SettingChange[] plan = [new(SettingChangeKind.Set, "DigestSize", "9"), new(SettingChangeKind.Set, "NoSuchKey", "1")];

        // Act
        var ok = Changes.TryApplyAll(SettingsOverrides.Empty, plan, out _, out var error);

        // Assert
        Assert.False(ok);
        Assert.Equal("Невідомий параметр.", error);
    }

    [Fact]
    public void TryApplyAll_WhenStoredStepIsOfRemovedProfileKind_RefusesItAndLaterKindsKeepTheirNumbers()
    {
        // Arrange
        SettingChange[] plan = [new((SettingChangeKind)10, "profile", "text")];

        // Act
        var ok = Changes.TryApplyAll(SettingsOverrides.Empty, plan, out _, out var error);

        // Assert
        Assert.False(ok);
        Assert.NotNull(error);
        Assert.Equal(11, (int)SettingChangeKind.ClearContext);
    }

    [Fact]
    public void Validate_WhenOverridesAreValid_ReturnsNull()
    {
        // Act
        var error = Changes.Validate(SettingsOverrides.Empty);

        // Assert
        Assert.Null(error);
    }
}
