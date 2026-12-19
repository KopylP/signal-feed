using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Chat;
using PostAgent.Chat.Intake;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Notifications;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.UnitTests.Mocks;
using Telegram.Bot.Types.Enums;

namespace PostAgent.UnitTests.Chat.Intake;

public sealed class ClearInboxTests
{
    private const long Owner = TestChats.Owner;
    private const long OtherChat = 43;

    private readonly Mock<IChatStateStore> _state = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();

    private ClearInbox Create(params long[] bound) =>
        new(ChatResolverFactory.For(bound.Length == 0 ? [TestChats.Owner] : bound), _state.Object, _notifier.Object, NullLogger<ClearInbox>.Instance);

    [Theory]
    [InlineData("/clear")]
    [InlineData("/clear@SeoFeedBot")]
    [InlineData("  /CLEAR ")]
    public async Task HandleAsync_WhenClearCommand_ForgetsSessionKeepsDigestAndReplies(string text)
    {
        // Arrange
        _state.SetupConversation(TestChats.Owner, ChatStateFactory.Conversation());

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text(text), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        var (chatId, saved) = Assert.Single(_state.Saves());
        Assert.Equal(TestChats.Owner, chatId);
        Assert.Equivalent(new { Session = (object?)null, Report = new { ReportId = "r1", Overview = "Огляд" }, ProcessedUpdateIds = new[] { 7L } }, saved);
        Assert.Equal([(TestChats.Owner, ChatTexts.Cleared)], _notifier.Replies());
    }

    [Theory]
    [InlineData(false)] // no conversation at all
    [InlineData(true)]  // a conversation with no session
    public async Task HandleAsync_WhenNothingToForget_RepliesClearedWithoutSaving(bool hasConversation)
    {
        // Arrange
        _state.SetupConversation(TestChats.Owner, hasConversation ? ChatStateFactory.Conversation(withSession: false) : null);

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text("/clear"), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        Assert.Empty(_state.Saves());
        Assert.Equal([(TestChats.Owner, ChatTexts.Cleared)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherBoundChatTypesIt_ClearsOnlyThatChat()
    {
        // Arrange
        _state.SetupConversation(TestChats.Owner, ChatStateFactory.Conversation());
        _state.SetupConversation(OtherChat, ChatStateFactory.Conversation("r2"));

        // Act
        await Create(TestChats.Owner, OtherChat).HandleAsync(TelegramUpdateFactory.Text("/clear", OtherChat), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([OtherChat], _state.Saves().Select(s => s.ChatId));
        Assert.Equal([(OtherChat, ChatTexts.Cleared)], _notifier.Replies());
    }

    [Theory]
    [InlineData(99L, ChatType.Private)]           // a chat that is not paired
    [InlineData(Owner, ChatType.Group)] // the paired id, but a group
    public async Task HandleAsync_WhenChatIsNotServed_IgnoresIt(long chatId, ChatType type)
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text("/clear", chatId, type), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(handled);
        Assert.Empty(_state.Invocations);
        Assert.Empty(_notifier.Invocations);
    }

    [Theory]
    [InlineData("clear")]
    [InlineData("/clearall")]
    [InlineData("/settings")]
    [InlineData(null)]
    public async Task HandleAsync_WhenNotClearCommand_LeavesItToOtherHandlers(string? text)
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text(text), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(handled);
        Assert.Empty(_state.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenConversationKeepsChanging_TriesThreeTimesAndRepliesFailed()
    {
        // Arrange
        _state.SetupConversation(TestChats.Owner, ChatStateFactory.Conversation());
        _state.SetupSaveConflict(TestChats.Owner);

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text("/clear"), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        Assert.Equal(3, _state.Saves().Count);
        Assert.Equal([(TestChats.Owner, ChatTexts.Failed)], _notifier.Replies());
    }
}
