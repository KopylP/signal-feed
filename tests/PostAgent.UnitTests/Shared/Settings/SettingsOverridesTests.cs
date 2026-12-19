using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SettingsOverridesTests
{
    private static readonly AgentOptions App = OptionsFactory.Valid(o =>
    {
        o.AlertSources = "chat";
        o.Watches = "ai";
    });

    [Fact]
    public void Effective_WhenBotSetNoLists_ReturnsAppListsWithSourcesVerified()
    {
        // Arrange
        var overrides = SettingsOverrides.Empty;

        // Act
        var sources = overrides.EffectiveSources(App);
        var alertSources = overrides.EffectiveAlertSources(App);
        var watches = overrides.EffectiveWatches(App);

        // Assert
        Assert.Equal([new SourceEntry("news", true), new SourceEntry("chat", true)], sources);
        Assert.Equal(["chat"], alertSources);
        Assert.Equal(["ai"], watches);
    }

    [Fact]
    public void Effective_WhenBotSetEmptyLists_ReturnsThemOverAppLists()
    {
        // Arrange
        var overrides = SettingsOverrides.Empty with { Sources = [new SourceEntry("fresh", false)], AlertSources = [], Watches = [] };

        // Act
        var sources = overrides.EffectiveSources(App);
        var alertSources = overrides.EffectiveAlertSources(App);
        var watches = overrides.EffectiveWatches(App);

        // Assert
        Assert.Equal([new SourceEntry("fresh", false)], sources);
        Assert.Empty(alertSources);
        Assert.Empty(watches);
    }
}
