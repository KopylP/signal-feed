using PostAgent.Shared.Settings;
using PostAgent.Shared.Topics;
using PostAgent.TestKit;
using PostAgent.TestKit.Settings;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SettingsEditorTests
{
    private const string Topic = "google core update";

    private readonly Mock<IOverridesStore> _store = new();
    private readonly Mock<IEffectiveOptions> _effective = EffectiveOptionsFactory.From(OptionsFactory.Valid());
    private readonly Mock<ITopicsToFollowQueue> _topics = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // App Settings: sources "news" and "chat", unless configure changes them.
    private SettingsEditor Editor(Action<AgentOptions>? configure = null) =>
        SettingsEditorFactory.Create(_store.Object, OptionsFactory.Valid(configure), _effective.Object, _topics.Object);

    private static SettingsOverrides WithValues(params (string Key, string Value)[] values) =>
        SettingsOverrides.Empty with { Values = values.ToDictionary(v => v.Key, v => v.Value) };

    [Fact]
    public async Task SetValueAsync_WhenValueIsValid_SavesItAndInvalidatesEffectiveOptions()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        var result = await Editor().SetValueAsync("DigestSize", "9", Ct);

        // Assert
        Assert.True(result.Ok);
        Assert.Equal("9", Assert.Single(_store.Saved()).Values["DigestSize"]);
        _effective.Verify(o => o.Invalidate(), Times.Once);
    }

    [Fact]
    public async Task SetValueAsync_WhenValueBreaksCrossFieldRule_ReturnsErrorNamingBothFieldsAndSavesNothing()
    {
        // Arrange (the rule only bites with a short retention: with 2 days the largest window and cooldown, 24 + 24, still fit)
        _store.SetupStored(null);
        var editor = Editor(o =>
        {
            o.RetentionDays = 1;
            o.AlertWindowHours = 20;
        });

        // Act
        var result = await editor.SetValueAsync("AlertCooldownHours", "10", Ct);

        // Assert
        Assert.False(result.Ok);
        Assert.Contains("AlertWindowHours", result.Error);
        Assert.Contains("AlertCooldownHours", result.Error);
        Assert.Empty(_store.Saved());
    }

    [Theory]
    [InlineData("DigestSize", "many")]
    [InlineData("DigestSize", "13")]
    [InlineData("ChatReasoningEffort", "extreme")]
    [InlineData("OpenAIModel", "gpt-unknown")]
    [InlineData("OpenAIApiKey", "stolen")]
    [InlineData("AlertQuietHours", "23-07")]
    public async Task SetValueAsync_WhenCatalogDoesNotAllowValue_ReturnsErrorAndSavesNothing(string key, string value)
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        var result = await Editor().SetValueAsync(key, value, Ct);

        // Assert
        Assert.False(result.Ok);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task SetValueAsync_WhenAnotherWriterSavesMeanwhile_AppliesChangeToNewerOverrides()
    {
        // Arrange
        _store.SetupChangedMeanwhile(null, SettingsOverrides.Empty with { HandledUpdateIds = [5L] });

        // Act
        var result = await Editor().SetValueAsync("DigestSize", "9", Ct);

        // Assert
        Assert.True(result.Ok);
        var saved = _store.Saved()[^1];
        Assert.Equal("9", saved.Values["DigestSize"]);
        Assert.Equal([5L], saved.HandledUpdateIds);
    }

    [Fact]
    public async Task SetValueAsync_WhenEverySaveConflicts_ReturnsErrorAfterThreeAttempts()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty);
        _store.SetupSaveConflict();

        // Act
        var result = await Editor().SetValueAsync("DigestSize", "9", Ct);

        // Assert
        Assert.False(result.Ok);
        Assert.Equal(3, _store.Saved().Count);
        _effective.Verify(o => o.Invalidate(), Times.Never);
    }

    [Fact]
    public async Task SetValueAsync_WhenBlobIsUnreadable_ReturnsUnreadableMessageAndSavesNothing()
    {
        // Arrange
        _store.SetupUnreadable();

        // Act
        var result = await Editor().SetValueAsync("DigestSize", "9", Ct);

        // Assert
        Assert.False(result.Ok);
        Assert.Equal(SettingsEditor.UnreadableMessage, result.Error);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task AddWatchAsync_WhenTopicIsNew_PublishesItOnce()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        await Editor().AddWatchAsync(Topic, Ct);

        // Assert
        _topics.Verify(q => q.EnqueueAsync(Topic, It.IsAny<CancellationToken>()), Times.Once);
        _topics.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AddWatchAsync_WhenTopicIsFollowedInOtherCase_PublishesNothing()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Watches = [Topic] });

        // Act
        await Editor().AddWatchAsync("Google Core Update", Ct);

        // Assert
        _topics.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AddWatchAsync_WhenTopicCannotBePublished_KeepsSavedTopic()
    {
        // Arrange
        _store.SetupStored(null);
        _topics.Setup(q => q.EnqueueAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("queue down"));

        // Act
        var result = await Editor().AddWatchAsync(Topic, Ct);

        // Assert
        Assert.True(result.Ok);
        Assert.Equal([Topic], Assert.Single(_store.Saved()).Watches);
    }

    [Fact]
    public async Task SetValueAsync_WhenTopicsAreFollowed_PublishesNothing()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Watches = [Topic] });

        // Act
        await Editor().SetValueAsync("DigestSize", "9", Ct);

        // Assert
        _topics.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ResetAsync_WhenAppSettingsAreInvalid_StillResets()
    {
        // Arrange
        _store.SetupStored(WithValues(("DigestSize", "5")));

        // Act
        var result = await Editor(o => o.DigestSize = 99).ResetAsync("DigestSize", Ct);

        // Assert
        Assert.True(result.Ok);
        Assert.False(Assert.Single(_store.Saved()).Values.ContainsKey("DigestSize"));
    }

    [Fact]
    public async Task ResetGroupAsync_WhenGroupHasOverrides_ResetsOnlyItsSettings()
    {
        // Arrange
        _store.SetupStored(WithValues(("DigestSize", "5"), ("InterestingThreshold", "6"), ("AlertThreshold", "8")));

        // Act
        await Editor().ResetGroupAsync(SettingGroup.Digest, Ct);

        // Assert
        Assert.Equal(["AlertThreshold"], Assert.Single(_store.Saved()).Values.Keys);
    }

    [Fact]
    public async Task ResetAllAsync_WhenTopicsAreFollowed_ReturnsThemToAppSetting()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Watches = [Topic] });

        // Act
        await Editor().ResetAllAsync(Ct);

        // Assert
        Assert.Null(Assert.Single(_store.Saved()).Watches);
    }

    [Fact]
    public async Task ResetAllAsync_WhenOverridesAreSet_ClearsAllButHandledIds()
    {
        // Arrange
        _store.SetupStored(WithValues(("DigestSize", "9")) with
        {
            Sources = [new SourceEntry("one", true)],
            AlertSources = ["one"],
            HandledUpdateIds = [7L],
        });

        // Act
        await Editor().ResetAllAsync(Ct);

        // Assert
        Assert.Equivalent(new { Values = new Dictionary<string, string>(), Sources = (object?)null, AlertSources = (object?)null, HandledUpdateIds = new[] { 7L } },
            Assert.Single(_store.Saved()));
    }

    [Fact]
    public async Task ResetAllAsync_WhenPromptsAreEditedAndProposalsWait_RemovesBoth()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with
        {
            PromptTexts = new Dictionary<string, string> { ["chat"] = "Own." },
            Proposals = [new SettingsProposal("7", [new SettingChange(SettingChangeKind.Set, "DigestSize", "8")], TestClock.Now + SettingsProposal.Lifetime)],
        });

        // Act
        await Editor().ResetAllAsync(Ct);

        // Assert
        var saved = Assert.Single(_store.Saved());
        Assert.Null(saved.PromptTexts);
        Assert.Null(saved.Proposals);
    }

    [Fact]
    public async Task ResetAllAsync_WhenBlobIsUnreadable_ReplacesIt()
    {
        // Arrange
        _store.SetupUnreadable();

        // Act
        var result = await Editor().ResetAllAsync(Ct);

        // Assert
        Assert.True(result.Ok);
        Assert.Single(_store.Saved());
    }

    [Fact]
    public async Task MarkSourceVerifiedAsync_WhenSourceIsNotVerified_MarksIt()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Sources = [new SourceEntry("news", true), new SourceEntry("fresh", false)] });

        // Act
        await Editor().MarkSourceVerifiedAsync("fresh", Ct);

        // Assert
        Assert.Equal([new SourceEntry("news", true), new SourceEntry("fresh", true)], Assert.Single(_store.Saved()).Sources);
    }

    [Fact]
    public async Task MarkSourceVerifiedAsync_WhenSourcesAreNotOverridden_SavesNothing()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        await Editor().MarkSourceVerifiedAsync("news", Ct);

        // Assert
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task MarkSourceVerifiedAsync_WhenBlobIsUnreadable_SavesNothing()
    {
        // Arrange
        _store.SetupUnreadable();

        // Act
        await Editor().MarkSourceVerifiedAsync("news", Ct);

        // Assert
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task AddSourceAsync_WhenSourceIsNew_AddsItUnverifiedAfterAppSources()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        var result = await Editor().AddSourceAsync("fresh", Ct);

        // Assert
        Assert.True(result.Ok);
        Assert.Equal([new SourceEntry("news", true), new SourceEntry("chat", true), new SourceEntry("fresh", false)], Assert.Single(_store.Saved()).Sources);
    }

    [Fact]
    public async Task AddSourceAsync_WhenSourceIsListed_SavesNothing()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        await Editor().AddSourceAsync("news", Ct);

        // Assert
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task RemoveSourceAsync_WhenSourceIsLast_ReturnsErrorAndSavesNothing()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        var result = await Editor(o => o.Sources = "only").RemoveSourceAsync("only", Ct);

        // Assert
        Assert.False(result.Ok);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task RemoveSourceAsync_WhenSourceIsAlertSource_RemovesItFromAlertsToo()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        await Editor(o => o.AlertSources = "chat").RemoveSourceAsync("chat", Ct);

        // Assert
        var saved = Assert.Single(_store.Saved());
        Assert.Equal(["news"], saved.Sources?.Select(s => s.Name));
        Assert.Equal([], saved.AlertSources);
    }

    [Fact]
    public async Task RemoveSourceAsync_WhenSourceIsMissing_ReturnsSuccessAndSavesNothing()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        var result = await Editor().RemoveSourceAsync("gone", Ct);

        // Assert
        Assert.True(result.Ok);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task ToggleAlertSourceAsync_WhenSourceIsNotAlertSource_AddsIt()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        await Editor().ToggleAlertSourceAsync("chat", Ct);

        // Assert
        Assert.Equal(["chat"], Assert.Single(_store.Saved()).AlertSources);
    }

    [Fact]
    public async Task ToggleAlertSourceAsync_WhenSourceIsAlertSource_RemovesIt()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { AlertSources = ["chat"] });

        // Act
        await Editor().ToggleAlertSourceAsync("chat", Ct);

        // Assert
        Assert.Equal([], Assert.Single(_store.Saved()).AlertSources);
    }

    [Fact]
    public async Task ToggleAlertSourceAsync_WhenSourceIsUnknown_SavesNothing()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        await Editor().ToggleAlertSourceAsync("unknown", Ct);

        // Assert
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task UnverifiedSourcesAsync_WhenSomeSourcesAreNew_ReturnsThem()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Sources = [new SourceEntry("old", true), new SourceEntry("fresh", false)] });

        // Act
        var unverified = await Editor().UnverifiedSourcesAsync(Ct);

        // Assert
        Assert.Equal(["fresh"], unverified);
    }
}
