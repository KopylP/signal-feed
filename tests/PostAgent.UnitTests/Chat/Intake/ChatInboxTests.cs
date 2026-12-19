using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Chat;
using PostAgent.Chat.Intake;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Notifications;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.UnitTests.Mocks;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace PostAgent.UnitTests.Chat.Intake;

public sealed class ChatInboxTests
{
    private const long Owner = TestChats.Owner;
    private const long OtherChat = 43;

    private static readonly DateTimeOffset SentAt = TelegramUpdateFactory.SentAt;

    private readonly Mock<IChatStateStore> _state = new();
    private readonly Mock<IChatQueue> _queue = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();

    public ChatInboxTests() => _state.SetupConversation(TestChats.Owner, ChatStateFactory.Conversation());

    private ChatInbox Create(params long[] bound) =>
        new(ChatResolverFactory.For(bound.Length == 0 ? [TestChats.Owner] : bound), _state.Object, _queue.Object, _notifier.Object,
            new FakeTimeProvider(TestClock.Now), NullLogger<ChatInbox>.Instance);

    private void VerifyQueued(ChatRequest request) =>
        _queue.Verify(q => q.EnqueueAsync(request, It.IsAny<CancellationToken>()), Times.Once);

    private void VerifyNothingQueued() =>
        _queue.Verify(q => q.EnqueueAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()), Times.Never);

    private ChatRequest Queued() => (ChatRequest)Assert.Single(_queue.Invocations).Arguments[0];

    [Fact]
    public async Task HandleAsync_WhenTextFromBoundChat_QueuesItWithReportIdAndSentAt()
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text("Розкажи про пункт 3", updateId: 777), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyQueued(new ChatRequest(777, "Розкажи про пункт 3", "r1", TestChats.Owner, SentAt));
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenPhotoHasCaption_QueuesCaptionWithImage()
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Photo("що на графіку?", updateId: 7), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyQueued(new ChatRequest(7, "що на графіку?", "r1", TestChats.Owner, SentAt, new QuestionImage("photo-7", "image/jpeg")));
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenPhotoHasNoCaption_AsksWhatIsInIt()
    {
        // Act
        await Create().HandleAsync(TelegramUpdateFactory.Photo(null), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(QuestionText.ImageQuestion, Queued().Text);
    }

    [Fact]
    public async Task HandleAsync_WhenPhotoCaptionIsCommand_DoesNotHandleIt()
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Photo("/start"), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(handled);
        VerifyNothingQueued();
    }

    [Fact]
    public async Task HandleAsync_WhenImageIsTooLarge_RefusesWithReply()
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Photo("що тут?", bytes: 6 * 1024 * 1024), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyNothingQueued();
        Assert.Equal([(TestChats.Owner, ChatTexts.ImageTooLarge)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenImageFileHasUnsupportedFormat_RefusesWithReply()
    {
        // Arrange
        var update = TelegramUpdateFactory.Text(null);
        update.Message!.Document = new Document { FileId = "heic", FileUniqueId = "heic", MimeType = "image/heic", FileSize = 100_000 };

        // Act
        var handled = await Create().HandleAsync(update, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyNothingQueued();
        Assert.Equal([(TestChats.Owner, ChatTexts.ImageUnsupported)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenFirstPhotoOfAlbum_ClaimsAlbumAndQueuesIt()
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Photo("порівняй", updateId: 1, album: "album-1"), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        var (chatId, saved) = Assert.Single(_state.Saves());
        Assert.Equal(TestChats.Owner, chatId);
        Assert.Equal(["album-1"], saved.AlbumIds);
        Assert.Equal(1, Queued().UpdateId);
    }

    [Fact]
    public async Task HandleAsync_WhenAlbumIsAlreadyAnswered_SkipsPhotoWithoutReply()
    {
        // Arrange
        _state.SetupConversation(TestChats.Owner, ChatStateFactory.Conversation(albums: "album-1"));

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Photo(null, updateId: 2, album: "album-1"), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyNothingQueued();
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenTextRepliesToPhoto_TakesPhotoAlong()
    {
        // Arrange
        var update = TelegramUpdateFactory.Text("а тут що?");
        update.Message!.ReplyToMessage = TelegramUpdateFactory.Photo(null, updateId: 9).Message;

        // Act
        await Create().HandleAsync(update, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new QuestionImage("photo-9", "image/jpeg"), Queued().Image);
    }

    [Fact]
    public async Task HandleAsync_WhenPartIsQuoted_SendsEscapedQuoteWithQuestion()
    {
        // Arrange
        var update = TelegramUpdateFactory.Text("expand on this");
        update.Message!.Quote = new TextQuote { Text = "AI authorship <b>Google</b>" };

        // Act
        await Create().HandleAsync(update, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("<quote>AI authorship &lt;b>Google&lt;/b></quote>\nexpand on this", Queued().Text);
    }

    [Fact]
    public async Task HandleAsync_WhenReplyWithoutQuote_UsesRepliedMessageAsQuote()
    {
        // Arrange
        var update = TelegramUpdateFactory.Text("expand on this");
        update.Message!.ReplyToMessage = new Message { Text = "AI authorship Google" };

        // Act
        await Create().HandleAsync(update, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("<quote>AI authorship Google</quote>\nexpand on this", Queued().Text);
    }

    [Fact]
    public async Task HandleAsync_WhenTextIsLong_CutsItTo2000Characters()
    {
        // Act
        await Create().HandleAsync(TelegramUpdateFactory.Text(new string('я', 5000)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2000, Queued().Text.Length);
    }

    [Theory]
    [InlineData(99L, ChatType.Private, "hello")]          // another chat
    [InlineData(Owner, ChatType.Group, "hello")] // the bound id, but a group
    [InlineData(Owner, ChatType.Private, null)]  // a sticker has neither text nor an image
    [InlineData(Owner, ChatType.Private, "   ")]
    [InlineData(Owner, ChatType.Private, "/start some-key")]
    [InlineData(Owner, ChatType.Private, "/start")]
    [InlineData(Owner, ChatType.Private, "/help")]
    public async Task HandleAsync_WhenNotAQuestionFromServedChat_IgnoresItWithoutReply(long chatId, ChatType type, string? text)
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text(text, chatId, type), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(handled);
        VerifyNothingQueued();
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenCallbackQuery_DoesNotHandleIt()
    {
        // Arrange
        var update = new Update { Id = 6, CallbackQuery = new CallbackQuery { Id = "cb", Data = "m" } };

        // Act
        var handled = await Create().HandleAsync(update, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(handled);
        VerifyNothingQueued();
    }

    [Fact]
    public async Task HandleAsync_WhenNoChatIsBound_IgnoresQuestion()
    {
        // Arrange
        var inbox = new ChatInbox(ChatResolverFactory.For(), _state.Object, _queue.Object, _notifier.Object,
            new FakeTimeProvider(TestClock.Now), NullLogger<ChatInbox>.Instance);

        // Act
        var handled = await inbox.HandleAsync(TelegramUpdateFactory.Text("hello"), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(handled);
        VerifyNothingQueued();
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenNoDigestYet_StartsEmptyConversationAndQueuesQuestion()
    {
        // Arrange
        _state.SetupConversationStartedOnFirstQuestion(TestChats.Owner, ChatStateFactory.BeforeAnyDigest());

        // Act
        await Create().HandleAsync(TelegramUpdateFactory.Text("hello"), TestContext.Current.CancellationToken);

        // Assert
        _state.Verify(s => s.TryStartAsync(TestChats.Owner, It.Is<ReportSnapshot>(r => !r.HasDigest && r.CreatedAt == TestClock.Now), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(string.Empty, Queued().ReportId);
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenConversationExists_DoesNotStartAnother()
    {
        // Act
        await Create().HandleAsync(TelegramUpdateFactory.Text("hello"), TestContext.Current.CancellationToken);

        // Assert
        _state.Verify(s => s.TryStartAsync(It.IsAny<long>(), It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenConversationCannotBeRead_RepliesFailed()
    {
        // Arrange
        _state.SetupConversationStartedOnFirstQuestion(TestChats.Owner, started: null);

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text("hello"), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyNothingQueued();
        Assert.Equal([(TestChats.Owner, ChatTexts.Failed)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenQueueFails_SwallowsFailure()
    {
        // Arrange
        _queue.Setup(q => q.EnqueueAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("queue down"));

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text("hello"), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherBoundChatAsks_QueuesItWithThatChatsDigest()
    {
        // Arrange
        _state.SetupConversation(OtherChat, ChatStateFactory.Conversation("r2"));

        // Act
        await Create(TestChats.Owner, OtherChat).HandleAsync(TelegramUpdateFactory.Text("питання", OtherChat, updateId: 5), TestContext.Current.CancellationToken);

        // Assert
        VerifyQueued(new ChatRequest(5, "питання", "r2", OtherChat, SentAt));
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherBoundChatHasNoConversation_StartsOnlyItsOwn()
    {
        // Arrange
        _state.SetupConversationStartedOnFirstQuestion(OtherChat, ChatStateFactory.BeforeAnyDigest());

        // Act
        await Create(TestChats.Owner, OtherChat).HandleAsync(TelegramUpdateFactory.Text("питання", OtherChat), TestContext.Current.CancellationToken);

        // Assert
        _state.Verify(s => s.TryStartAsync(OtherChat, It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()), Times.Once);
        _state.Verify(s => s.TryStartAsync(TestChats.Owner, It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal((OtherChat, string.Empty), (Queued().ChatId, Queued().ReportId));
    }
}
