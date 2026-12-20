using Microsoft.Extensions.Time.Testing;
using PostAgent.SettingsMenu;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.TestKit.SettingsMenu;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.SettingsMenu;

// The controller drives the real editor and proposals; the store holds the state before, its saves are the state after.
public sealed class MenuControllerTests
{
    private static readonly long Owner = TestChats.Owner;
    private const int MenuMessage = 7;

    private readonly Mock<IOverridesStore> _store = new();
    private readonly Mock<ITelegramPanel> _panel = new();
    private readonly FakeTimeProvider _time = new(TestClock.Now);

    public MenuControllerTests() => _store.SetupStored(null);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private MenuController Controller(AgentOptions? options = null) => SettingsMenuFactory.Controller(_store.Object, _panel.Object, _time, options);

    private Task PressAsync(MenuAction action, AgentOptions? options = null) => Controller(options).HandleCallbackAsync(Owner, MenuMessage, action, Ct);

    private static PendingInput Question(string key, string action = "set", long? chatId = null) =>
        new(key, action, MenuMessage, TestClock.Now.AddMinutes(10), chatId ?? Owner);

    private void SetupQuestion(PendingInput question) => _store.SetupStored(SettingsOverrides.Empty with { Pending = question });

    private void SetupProposal(DateTimeOffset expiresAt) =>
        _store.SetupStored(SettingsOverrides.Empty with
        {
            Proposals = [new SettingsProposal("5", [new SettingChange(SettingChangeKind.Set, "DigestSize", "8")], expiresAt, Owner)],
        });

    // The screen that replaced the menu message.
    private (string Html, InlineKeyboard Keyboard) Shown()
    {
        var (chatId, messageId, html, keyboard) = Assert.Single(_panel.Edited());
        Assert.Equal((Owner, MenuMessage), (chatId, messageId));
        return (html, keyboard);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenNumberIsPressedTwice_SetsTargetValueBothTimes()
    {
        // Act
        await PressAsync(MenuAction.SetInt("DigestSize", 8));
        await PressAsync(MenuAction.SetInt("DigestSize", 8));

        // Assert
        Assert.Equal(["8", "8"], _store.Saved().Select(o => o.Values["DigestSize"]));
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenNumberIsSet_ShowsItsGroup()
    {
        // Act
        await PressAsync(MenuAction.SetInt("DigestSize", 8));

        // Assert
        Assert.StartsWith("<b>📰 Дайджест</b>\n\n", Shown().Html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenModelIsChosen_SavesIt()
    {
        // Act
        await PressAsync(MenuAction.Choose("OpenAIChatModel", 2));

        // Assert
        Assert.Equal("gpt-6.1-sol", Assert.Single(_store.Saved()).Values["OpenAIChatModel"]);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenChoiceIsOpened_ShowsChoicesWithoutSaving()
    {
        // Act
        await PressAsync(MenuAction.OpenChoice("OpenAIModel"));

        // Assert
        Assert.Equal(["c:OpenAIModel:0", "c:OpenAIModel:1", "c:OpenAIModel:2", "g:Models"], Shown().Keyboard.ButtonData());
        Assert.Empty(_store.Saved());
    }

    [Theory]
    [InlineData("n:OpenAIApiKey:1")]
    [InlineData("c:OpenAIModel:99")]
    [InlineData("c:OpenAIModel:-1")]
    [InlineData("o:DigestSize")]
    [InlineData("t:DigestSize")]
    [InlineData("r:Nope")]
    public async Task HandleCallbackAsync_WhenButtonIsOutsideCatalog_ChangesAndShowsNothing(string data)
    {
        // Act
        await PressAsync(CallbackData.Decode(data)!);

        // Assert
        Assert.Empty(_store.Saved());
        Assert.Empty(_panel.Invocations);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenValueBreaksAnotherRule_SavesNothingAndNamesFields()
    {
        // The rule only bites with a short retention: with 2 days the largest window and cooldown (24 + 24) still fit.
        // Arrange
        var options = OptionsFactory.Valid(o =>
        {
            o.RetentionDays = 1;
            o.AlertWindowHours = 20;
        });

        // Act
        await PressAsync(MenuAction.SetInt("AlertCooldownHours", 10), options);

        // Assert
        Assert.Empty(_store.Saved());
        var html = Shown().Html;
        Assert.Contains("⚠️", html);
        Assert.Contains("AlertWindowHours", html);
        Assert.Contains("AlertCooldownHours", html);
    }

    [Theory]
    [InlineData("AlertQuietHours", SettingsMenuTexts.AskQuietHours)]
    [InlineData("AlertTimeZone", SettingsMenuTexts.AskValue)]
    public async Task HandleCallbackAsync_WhenTextIsAsked_StoresQuestionForTenMinutesAndAsksIt(string key, string question)
    {
        // Act
        await PressAsync(MenuAction.AskText(key));

        // Assert
        Assert.Equal(Question(key), Assert.Single(_store.Saved()).Pending);
        Assert.Contains(question, Shown().Html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenSourceIsAsked_StoresQuestionForTenMinutesAndAsksIt()
    {
        // Act
        await PressAsync(MenuAction.AddSource);

        // Assert
        Assert.Equal(Question("Sources", "add-source"), Assert.Single(_store.Saved()).Pending);
        Assert.Contains(SettingsMenuTexts.AskSource, Shown().Html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenCancelled_ClearsQuestionAndShowsMainScreen()
    {
        // Arrange
        SetupQuestion(Question("AlertQuietHours"));

        // Act
        await PressAsync(MenuAction.Cancel);

        // Assert
        Assert.Null(Assert.Single(_store.Saved()).Pending);
        Assert.Equal(SettingsMenuTexts.MainTitle, Shown().Html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenAnotherChatOpensMainScreen_KeepsQuestion()
    {
        // Arrange
        SetupQuestion(Question("AlertQuietHours", chatId: 43));

        // Act
        await PressAsync(MenuAction.Main);

        // Assert
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenMessageCannotBeEdited_SendsScreenAsNewMessage()
    {
        // Arrange
        _panel.SetupEditFailure(new InvalidOperationException("message to edit not found"));

        // Act
        await PressAsync(MenuAction.OpenGroup(SettingGroup.Digest));

        // Assert
        var (chatId, html, _) = Assert.Single(_panel.Sent());
        Assert.Equal(Owner, chatId);
        Assert.StartsWith("<b>📰 Дайджест</b>", html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenValueIsReset_ReturnsItToAppSetting()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Values = new Dictionary<string, string> { ["DigestSize"] = "9", ["InterestingThreshold"] = "6" } });

        // Act
        await PressAsync(MenuAction.Reset("DigestSize"));

        // Assert
        Assert.Equal(new Dictionary<string, string> { ["InterestingThreshold"] = "6" }, Assert.Single(_store.Saved()).Values);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenSourcesAreOpened_ListsAppSettingSourcesAsVerified()
    {
        // Act
        await PressAsync(MenuAction.OpenSources);

        // Assert
        Assert.Contains("✅ @news\n✅ @chat", Shown().Html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenAlertIsToggled_SavesSourceAsAlertSource()
    {
        // Act
        await PressAsync(MenuAction.ToggleAlert("chat"));

        // Assert
        Assert.Equal(["chat"], Assert.Single(_store.Saved()).AlertSources);
        Assert.StartsWith("<b>📡 Джерела</b>\n\n", Shown().Html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenSourceIsRemoved_SavesListWithoutIt()
    {
        // Act
        await PressAsync(MenuAction.RemoveSource("news"));

        // Assert
        Assert.Equal([new SourceEntry("chat", true)], Assert.Single(_store.Saved()).Sources);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenLastSourceIsRemoved_RefusesWithNote()
    {
        // Act
        await PressAsync(MenuAction.RemoveSource("only"), OptionsFactory.Valid(o => o.Sources = "only"));

        // Assert
        Assert.Empty(_store.Saved());
        Assert.StartsWith("<b>📡 Джерела</b>\n⚠️ ", Shown().Html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenSourcesGroupIsReset_HandsBothListsBackToAppSettings()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Sources = [new SourceEntry("chat", true)], AlertSources = ["chat"] });

        // Act
        await PressAsync(MenuAction.ResetGroup(SettingGroup.Sources));

        // Assert
        var saved = Assert.Single(_store.Saved());
        Assert.Null(saved.Sources);
        Assert.Null(saved.AlertSources);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenBlobIsUnreadable_MainScreenSaysSo()
    {
        // Arrange
        _store.SetupUnreadable();

        // Act
        await PressAsync(MenuAction.Main);

        // Assert
        Assert.Contains(SettingsMenuTexts.OverridesUnreadable, Shown().Html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenEverythingIsResetOverUnreadableBlob_ReplacesItWithEmptySettings()
    {
        // Arrange
        _store.SetupUnreadable();

        // Act
        await PressAsync(MenuAction.ResetAll);

        // Assert
        _store.Verify(s => s.TrySaveAsync(It.Is<OverridesHandle?>(h => h!.Unreadable), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Empty(Assert.Single(_store.Saved()).Values);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenProposalIsApplied_SavesItsChangesAndShowsThem()
    {
        // Arrange
        SetupProposal(TestClock.Now + SettingsProposal.Lifetime);

        // Act
        await PressAsync(MenuAction.ApplyProposal("5"));

        // Assert
        var saved = Assert.Single(_store.Saved());
        Assert.Equal("8", saved.Values["DigestSize"]);
        Assert.Empty(saved.Proposals!);
        var (html, keyboard) = Shown();
        Assert.Contains("Застосовано", html);
        Assert.Empty(keyboard.Rows);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenProposalIsGone_LeavesMessageAsItIs()
    {
        // A second tap: the first one removed the proposal and wrote "applied" into the message.
        // Act
        await PressAsync(MenuAction.ApplyProposal("5"));

        // Assert
        Assert.Empty(_store.Saved());
        Assert.Empty(_panel.Invocations);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenProposalExpired_SavesNothingAndSaysSo()
    {
        // Arrange
        SetupProposal(TestClock.Now);

        // Act
        await PressAsync(MenuAction.ApplyProposal("5"));

        // Assert
        Assert.Empty(_store.Saved());
        Assert.Equal(SettingsProposalMessage.Expired, Shown().Html);
    }

    [Fact]
    public async Task HandleCallbackAsync_WhenProposalIsDeclined_RemovesItWithoutChangingSettings()
    {
        // Arrange
        SetupProposal(TestClock.Now + SettingsProposal.Lifetime);

        // Act
        await PressAsync(MenuAction.DeclineProposal("5"));

        // Assert
        var saved = Assert.Single(_store.Saved());
        Assert.Empty(saved.Values);
        Assert.Empty(saved.Proposals!);
        Assert.Equal(SettingsProposalMessage.Declined, Shown().Html);
    }

    [Fact]
    public async Task HandleCommandAsync_WhenSettingsIsAsked_SendsMainScreenAsNewMessage()
    {
        // Act
        await Controller().HandleCommandAsync(Owner, "/settings", Ct);

        // Assert
        var (chatId, html, keyboard) = Assert.Single(_panel.Sent());
        Assert.Equal((Owner, SettingsMenuTexts.MainTitle), (chatId, html));
        Assert.Equal(["s", "g:Digest", "g:Alerts", "g:Collecting", "g:Chat", "g:Models"], keyboard.ButtonData());
    }

    [Fact]
    public async Task HandleCommandAsync_WhenCancelIsAsked_ClearsQuestionAndSaysCancelled()
    {
        // Arrange
        SetupQuestion(Question("AlertQuietHours"));

        // Act
        await Controller().HandleCommandAsync(Owner, "/cancel", Ct);

        // Assert
        Assert.Null(Assert.Single(_store.Saved()).Pending);
        _panel.Verify(p => p.SendAsync(Owner, SettingsMenuTexts.Cancelled, InlineKeyboard.Empty, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleTextAsync_WhenQuestionIsPending_SavesTrimmedAnswerAndClearsQuestion()
    {
        // Arrange
        SetupQuestion(Question("AlertQuietHours"));

        // Act
        var handled = await Controller().HandleTextAsync(Owner, " 23:00-07:00 ", Ct);

        // Assert
        Assert.True(handled);
        var saved = _store.Saved();
        Assert.Equal("23:00-07:00", saved[0].Values["AlertQuietHours"]);
        Assert.Null(saved[^1].Pending);
        Assert.StartsWith("<b>🚨 Алерти</b>\n" + SettingsMenuTexts.Saved, Shown().Html);
    }

    [Fact]
    public async Task HandleTextAsync_WhenQuietHoursAnswerIsDash_TurnsThemOff()
    {
        // Arrange
        SetupQuestion(Question("AlertQuietHours"));

        // Act
        await Controller().HandleTextAsync(Owner, "-", Ct);

        // Assert
        Assert.Equal(string.Empty, _store.Saved()[0].Values["AlertQuietHours"]);
    }

    [Fact]
    public async Task HandleTextAsync_WhenAnswerIsInvalid_KeepsQuestionAndExplains()
    {
        // Arrange
        SetupQuestion(Question("AlertQuietHours"));

        // Act
        var handled = await Controller().HandleTextAsync(Owner, "23-07", Ct);

        // Assert
        Assert.True(handled);
        Assert.Empty(_store.Saved());
        var html = Shown().Html;
        Assert.Contains(SettingsMenuTexts.AskQuietHours, html);
        Assert.Contains("⚠️", html);
    }

    [Fact]
    public async Task HandleTextAsync_WhenNoQuestionIsPending_LeavesTextToChat()
    {
        // Act
        var handled = await Controller().HandleTextAsync(Owner, "23:00-07:00", Ct);

        // Assert
        Assert.False(handled);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task HandleTextAsync_WhenQuestionExpired_LeavesTextToChat()
    {
        // Arrange
        SetupQuestion(Question("AlertQuietHours"));
        _time.Advance(TimeSpan.FromMinutes(10));

        // Act
        var handled = await Controller().HandleTextAsync(Owner, "23:00-07:00", Ct);

        // Assert
        Assert.False(handled);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task HandleTextAsync_WhenQuestionWasAskedInAnotherChat_LeavesTextToChat()
    {
        // Arrange
        SetupQuestion(Question("AlertQuietHours", chatId: 43));

        // Act
        var handled = await Controller().HandleTextAsync(Owner, "23:00-07:00", Ct);

        // Assert
        Assert.False(handled);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task HandleTextAsync_WhenSourceIsTyped_AddsItUnverifiedAndClearsQuestion()
    {
        // Arrange
        SetupQuestion(Question("Sources", "add-source"));

        // Act
        var handled = await Controller().HandleTextAsync(Owner, "https://t.me/Fresh_One", Ct);

        // Assert
        Assert.True(handled);
        var saved = _store.Saved();
        Assert.Equal(new SourceEntry("fresh_one", false), saved[0].Sources![^1]);
        Assert.Null(saved[^1].Pending);
        Assert.StartsWith("<b>📡 Джерела</b>\n" + SettingsMenuTexts.SourceAdded, Shown().Html);
    }

    [Fact]
    public async Task HandleTextAsync_WhenTypedSourceIsNotUsername_KeepsQuestionAndExplains()
    {
        // Arrange
        SetupQuestion(Question("Sources", "add-source"));

        // Act
        var handled = await Controller().HandleTextAsync(Owner, "два слова", Ct);

        // Assert
        Assert.True(handled);
        Assert.Empty(_store.Saved());
        Assert.Equal(MenuScreens.AskSource(SettingsMenuTexts.BadSourceName).Html, Shown().Html);
    }
}
