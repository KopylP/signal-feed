using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.SettingsMenu;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.TestKit.SettingsMenu;
using PostAgent.UnitTests.Mocks;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace PostAgent.UnitTests.SettingsMenu;

// The inbox decides what is the menu's: what the menu then does is MenuControllerTests.
public sealed class SettingsInboxTests
{
    private static readonly long Owner = TestChats.Owner;
    private static readonly long SecondChat = TestChats.Other();

    private readonly Mock<IOverridesStore> _store = new();
    private readonly Mock<ITelegramPanel> _panel = new();
    private readonly FakeTimeProvider _time = new(TestClock.Now);

    public SettingsInboxTests() => _store.SetupStored(null);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<bool> HandleAsync(Update update, long[]? bound = null)
    {
        var options = OptionsFactory.Valid();
        var inbox = new SettingsInbox(ChatResolverFactory.For(bound ?? [Owner, SecondChat]), _store.Object,
            SettingsMenuFactory.Menu(_store.Object, options), SettingsMenuFactory.Controller(_store.Object, _panel.Object, _time, options),
            _panel.Object, _time, NullLogger<SettingsInbox>.Instance);
        return inbox.HandleAsync(update, Ct);
    }

    private static PendingInput Question(long? chatId = null, int minutesLeft = 10) =>
        new("AlertQuietHours", "set", 7, TestClock.Now.AddMinutes(minutesLeft), chatId ?? Owner);

    private void SetupStored(PendingInput? question = null, params long[] handled) =>
        _store.SetupStored(SettingsOverrides.Empty with { Pending = question, HandledUpdateIds = handled.ToList() });

    private void VerifyNothingSaved() =>
        _store.Verify(s => s.TrySaveAsync(It.IsAny<OverridesHandle?>(), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>()), Times.Never);

    [Fact]
    public async Task HandleAsync_WhenSettingsCommandIsAddressedToBot_RecordsUpdateAndSendsMainScreen()
    {
        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("/settings@signal_bot", updateId: 3));

        // Assert
        Assert.True(handled);
        Assert.Equal([3L], _store.Saved()[0].HandledUpdateIds);
        var (chatId, html, _) = Assert.Single(_panel.Sent());
        Assert.Equal((Owner, SettingsMenuTexts.MainTitle), (chatId, html));
    }

    [Fact]
    public async Task HandleAsync_WhenSecondBoundChatAsks_SendsMenuThere()
    {
        // Act
        await HandleAsync(TelegramUpdateFactory.Text("/settings", SecondChat));

        // Assert
        Assert.Equal(SecondChat, Assert.Single(_panel.Sent()).ChatId);
    }

    [Fact]
    public async Task HandleAsync_WhenButtonIsPressed_AnswersPressAndActsOnIt()
    {
        // Arrange
        var size = Any.Int(1, AgentOptions.MaxDigestItems).ToString(CultureInfo.InvariantCulture);
        var press = TelegramUpdateFactory.Callback($"n:DigestSize:{size}");

        // Act
        var handled = await HandleAsync(press);

        // Assert
        Assert.True(handled);
        Assert.Equal(press.CallbackQuery?.Id, Assert.Single(_panel.AnsweredCallbacks()));
        Assert.Equal(size, _store.Saved()[^1].Values["DigestSize"]);
        Assert.Equal(press.CallbackQuery?.Message?.Id, Assert.Single(_panel.Edited()).MessageId);
    }

    [Fact]
    public async Task HandleAsync_WhenButtonDataIsUnknown_AnswersPressAndChangesNothing()
    {
        // Arrange
        var press = TelegramUpdateFactory.Callback(Any.String("garbage"));

        // Act
        var handled = await HandleAsync(press);

        // Assert
        Assert.True(handled);
        Assert.Equal(press.CallbackQuery?.Id, Assert.Single(_panel.AnsweredCallbacks()));
        Assert.Empty(Assert.Single(_store.Saved()).Values);
        Assert.Empty(_panel.Edited());
    }

    [Fact]
    public async Task HandleAsync_WhenButtonIsPressedInUnboundChat_SwallowsItSilently()
    {
        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Callback("n:DigestSize:9", chatId: Any.Except(Owner, SecondChat)));

        // Assert
        Assert.True(handled);
        VerifyNothingSaved();
        Assert.Empty(_panel.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenButtonIsPressedInGroupChat_SwallowsItSilently()
    {
        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Callback("n:DigestSize:9", type: ChatType.Group));

        // Assert
        Assert.True(handled);
        VerifyNothingSaved();
        Assert.Empty(_panel.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenCommandComesFromGroupChat_LeavesItToOthers()
    {
        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("/settings", type: ChatType.Group));

        // Assert
        Assert.False(handled);
        Assert.Empty(_panel.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenNoChatIsBound_LeavesUpdateToOthers()
    {
        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("/settings"), bound: []);

        // Assert
        Assert.False(handled);
        _store.VerifyNoOtherCalls();
        Assert.Empty(_panel.Invocations);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HandleAsync_WhenUpdateWasHandled_ClaimsItAndDoesNothingAgain(bool buttonPress)
    {
        // Telegram resends an update it thinks was lost; a resent answer must not reach the chat as a question either.
        // Arrange
        SetupStored(Question(), handled: 5);
        var update = buttonPress ? TelegramUpdateFactory.Callback("n:DigestSize:9", updateId: 5) : TelegramUpdateFactory.Text("23:00-07:00", updateId: 5);

        // Act
        var handled = await HandleAsync(update);

        // Assert
        Assert.True(handled);
        VerifyNothingSaved();
        Assert.Empty(_panel.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenLowerIdFollowsHigherOne_HandlesIt()
    {
        // A set of ids, not a watermark: Telegram delivers in parallel.
        // Arrange
        SetupStored(handled: 101);

        // Act
        await HandleAsync(TelegramUpdateFactory.Callback("n:InterestingThreshold:6", updateId: 100));

        // Assert
        Assert.Equal("6", _store.Saved()[^1].Values["InterestingThreshold"]);
    }

    [Fact]
    public async Task HandleAsync_WhenTextHasNoQuestion_LeavesItToChat()
    {
        // Arrange
        SetupStored(handled: 9000);

        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("розкажи про пункт 3", updateId: 12));

        // Assert
        Assert.False(handled);
        VerifyNothingSaved();
    }

    [Fact]
    public async Task HandleAsync_WhenMessageHasNoText_LeavesItToChat()
    {
        // Arrange
        SetupStored(Question());

        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Photo(caption: null));

        // Assert
        Assert.False(handled);
        VerifyNothingSaved();
    }

    [Fact]
    public async Task HandleAsync_WhenQuestionIsAnswered_RecordsUpdateAndSavesAnswer()
    {
        // Arrange
        SetupStored(Question());

        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("23:00-07:00", updateId: 2));

        // Assert
        Assert.True(handled);
        var saved = _store.Saved();
        Assert.Equal([2L], saved[0].HandledUpdateIds);
        Assert.Equal("23:00-07:00", saved[1].Values["AlertQuietHours"]);
    }

    [Fact]
    public async Task HandleAsync_WhenQuestionExpired_ClearsItOnceAndLeavesTextToChat()
    {
        // An abandoned question must not cost a blob write for every chat message from now on.
        // Arrange
        SetupStored(Question(minutesLeft: -1));

        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("не відповідь, а питання"));

        // Assert
        Assert.False(handled);
        Assert.Null(Assert.Single(_store.Saved()).Pending);
    }

    [Fact]
    public async Task HandleAsync_WhenQuestionWasAskedInAnotherChat_LeavesTextToChat()
    {
        // Arrange
        SetupStored(Question(chatId: Owner));

        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("23:00-07:00", SecondChat));

        // Assert
        Assert.False(handled);
        VerifyNothingSaved();
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherCommandArrivesWhileAsked_ClearsQuestionAndLeavesCommand()
    {
        // Arrange
        SetupStored(Question());

        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("/help"));

        // Assert
        Assert.False(handled);
        Assert.Null(Assert.Single(_store.Saved()).Pending);
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherChatSendsCommand_KeepsQuestionOfFirstChat()
    {
        // Arrange
        SetupStored(Question(chatId: Owner));

        // Act
        await HandleAsync(TelegramUpdateFactory.Text("/help", SecondChat));
        await HandleAsync(TelegramUpdateFactory.Text("/settings", SecondChat, updateId: 2));

        // Assert
        Assert.All(_store.Saved(), saved => Assert.Equal(Question(chatId: Owner), saved.Pending));
    }

    [Fact]
    public async Task HandleAsync_WhenCancelCommandArrives_ClearsQuestionAndSaysCancelled()
    {
        // Arrange
        SetupStored(Question());

        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("/cancel", updateId: 2));

        // Assert
        Assert.True(handled);
        Assert.Null(_store.Saved()[^1].Pending);
        Assert.Equal(SettingsMenuTexts.Cancelled, Assert.Single(_panel.Sent()).Html);
    }

    [Fact]
    public async Task HandleAsync_WhenBlobIsUnreadable_OpensMenuWithResetWithoutRecordingUpdate()
    {
        // Arrange
        _store.SetupUnreadable();

        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("/settings"));

        // Assert
        Assert.True(handled);
        VerifyNothingSaved();
        var (_, html, keyboard) = Assert.Single(_panel.Sent());
        Assert.Contains(SettingsMenuTexts.OverridesUnreadable, html);
        Assert.Contains("ra", keyboard.ButtonData());
    }

    [Fact]
    public async Task HandleAsync_WhenBlobCannotBeLoaded_LeavesUpdateToChat()
    {
        // The chat must keep working when the settings storage is down.
        // Arrange
        _store.SetupLoadFailure(new InvalidOperationException("storage down"));

        // Act
        var handled = await HandleAsync(TelegramUpdateFactory.Text("/settings"));

        // Assert
        Assert.False(handled);
        Assert.Empty(_panel.Invocations);
    }
}
