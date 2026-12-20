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
    private static readonly long Owner = TestChats.Owner;
    private static readonly long OtherChat = TestChats.Other();

    private static readonly DateTimeOffset SentAt = TelegramUpdateFactory.SentAt;

    private readonly Mock<IChatStateStore> _state = new();
    private readonly Mock<IChatQueue> _queue = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();

    // The owner's conversation and a question about it: any text, any update.
    private readonly ChatState _conversation = ChatStateFactory.Conversation();
    private readonly string _question = Any.String("питання");
    private readonly int _updateId = Any.Of<int>();

    public ChatInboxTests() => _state.SetupConversation(Owner, _conversation);

    private ChatInbox Create(params long[] bound) =>
        new(ChatResolverFactory.For(bound.Length == 0 ? [Owner] : bound), _state.Object, _queue.Object, _notifier.Object,
            new FakeTimeProvider(TestClock.Now), NullLogger<ChatInbox>.Instance);

    private void VerifyQueued(ChatRequest request) =>
        _queue.Verify(q => q.EnqueueAsync(request, It.IsAny<CancellationToken>()), Times.Once);

    private void VerifyNothingQueued() =>
        _queue.Verify(q => q.EnqueueAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()), Times.Never);

    private ChatRequest Queued() => Assert.Single(_queue.Invocations).Argument<ChatRequest>(0);

    [Fact]
    public async Task HandleAsync_WhenTextFromBoundChat_QueuesItWithReportIdAndSentAt()
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text(_question, updateId: _updateId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyQueued(new ChatRequest(_updateId, _question, _conversation.Report.ReportId, Owner, SentAt));
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenPhotoHasCaption_QueuesCaptionWithImage()
    {
        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Photo(_question, updateId: _updateId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyQueued(new ChatRequest(_updateId, _question, _conversation.Report.ReportId, Owner, SentAt, new QuestionImage($"photo-{_updateId}", "image/jpeg")));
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
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Photo(_question, bytes: Any.Long(ImageAttachment.MaxBytes + 1, 20 * 1024 * 1024)), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyNothingQueued();
        Assert.Equal([(Owner, ChatTexts.ImageTooLarge)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenImageFileHasUnsupportedFormat_RefusesWithReply()
    {
        // Arrange
        var update = TelegramUpdateFactory.Text(null);
        update.Message!.Document = new Document { FileId = Any.String(), FileUniqueId = Any.String(), MimeType = "image/heic", FileSize = Any.Long(1, ImageAttachment.MaxBytes) };

        // Act
        var handled = await Create().HandleAsync(update, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyNothingQueued();
        Assert.Equal([(Owner, ChatTexts.ImageUnsupported)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenFirstPhotoOfAlbum_ClaimsAlbumAndQueuesIt()
    {
        // Arrange
        var album = Any.String("album-");

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Photo(_question, updateId: _updateId, album: album), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        var (chatId, saved) = Assert.Single(_state.Saves());
        Assert.Equal(Owner, chatId);
        Assert.Equal([album], saved.AlbumIds);
        Assert.Equal(_updateId, Queued().UpdateId);
    }

    [Fact]
    public async Task HandleAsync_WhenAlbumIsAlreadyAnswered_SkipsPhotoWithoutReply()
    {
        // Arrange
        var album = Any.String("album-");
        _state.SetupConversation(Owner, ChatStateFactory.Conversation(albums: album));

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Photo(null, album: album), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyNothingQueued();
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenTextRepliesToPhoto_TakesPhotoAlong()
    {
        // Arrange
        var photoUpdate = Any.Of<int>();
        var update = TelegramUpdateFactory.Text(_question);
        update.Message!.ReplyToMessage = TelegramUpdateFactory.Photo(null, updateId: photoUpdate).Message;

        // Act
        await Create().HandleAsync(update, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new QuestionImage($"photo-{photoUpdate}", "image/jpeg"), Queued().Image);
    }

    [Fact]
    public async Task HandleAsync_WhenPartIsQuoted_SendsEscapedQuoteWithQuestion()
    {
        // Arrange
        var update = TelegramUpdateFactory.Text(_question);
        update.Message!.Quote = new TextQuote { Text = "AI authorship <b>Google</b>" };

        // Act
        await Create().HandleAsync(update, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal($"<quote>AI authorship &lt;b>Google&lt;/b></quote>\n{_question}", Queued().Text);
    }

    [Fact]
    public async Task HandleAsync_WhenReplyWithoutQuote_UsesRepliedMessageAsQuote()
    {
        // Arrange
        var replied = Any.String("replied");
        var update = TelegramUpdateFactory.Text(_question);
        update.Message!.ReplyToMessage = new Message { Text = replied };

        // Act
        await Create().HandleAsync(update, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal($"<quote>{replied}</quote>\n{_question}", Queued().Text);
    }

    [Fact]
    public async Task HandleAsync_WhenTextIsLong_CutsItTo2000Characters()
    {
        // Act
        await Create().HandleAsync(TelegramUpdateFactory.Text(Any.Text(Any.Int(2001, 10_000))), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2000, Queued().Text.Length);
    }

    [Theory]
    [InlineData(false, ChatType.Private, "питання")] // another chat
    [InlineData(true, ChatType.Group, "питання")]    // the bound id, but a group
    [InlineData(true, ChatType.Private, null)]     // a sticker has neither text nor an image
    [InlineData(true, ChatType.Private, "   ")]
    [InlineData(true, ChatType.Private, "/start some-key")]
    [InlineData(true, ChatType.Private, "/start")]
    [InlineData(true, ChatType.Private, "/help")]
    public async Task HandleAsync_WhenNotAQuestionFromServedChat_IgnoresItWithoutReply(bool fromOwner, ChatType type, string? text)
    {
        // Arrange
        var chatId = fromOwner ? Owner : OtherChat;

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
        var update = TelegramUpdateFactory.Callback(Any.String());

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
        var handled = await inbox.HandleAsync(TelegramUpdateFactory.Text(_question), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(handled);
        VerifyNothingQueued();
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenNoDigestYet_StartsEmptyConversationAndQueuesQuestion()
    {
        // Arrange
        _state.SetupConversationStartedOnFirstQuestion(Owner, ChatStateFactory.BeforeAnyDigest());

        // Act
        await Create().HandleAsync(TelegramUpdateFactory.Text(_question), TestContext.Current.CancellationToken);

        // Assert
        _state.Verify(s => s.TryStartAsync(Owner, It.Is<ReportSnapshot>(r => !r.HasDigest && r.CreatedAt == TestClock.Now), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(string.Empty, Queued().ReportId);
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenConversationExists_DoesNotStartAnother()
    {
        // Act
        await Create().HandleAsync(TelegramUpdateFactory.Text(_question), TestContext.Current.CancellationToken);

        // Assert
        _state.Verify(s => s.TryStartAsync(It.IsAny<long>(), It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenConversationCannotBeRead_RepliesFailed()
    {
        // Arrange
        _state.SetupConversationStartedOnFirstQuestion(Owner, started: null);

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text(_question), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        VerifyNothingQueued();
        Assert.Equal([(Owner, ChatTexts.Failed)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenQueueFails_SwallowsFailure()
    {
        // Arrange
        _queue.Setup(q => q.EnqueueAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException(Any.String()));

        // Act
        var handled = await Create().HandleAsync(TelegramUpdateFactory.Text(_question), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(handled);
        Assert.Empty(_notifier.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherBoundChatAsks_QueuesItWithThatChatsDigest()
    {
        // Arrange
        var other = ChatStateFactory.Conversation();
        _state.SetupConversation(OtherChat, other);

        // Act
        await Create(Owner, OtherChat).HandleAsync(TelegramUpdateFactory.Text(_question, OtherChat, updateId: _updateId), TestContext.Current.CancellationToken);

        // Assert
        VerifyQueued(new ChatRequest(_updateId, _question, other.Report.ReportId, OtherChat, SentAt));
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherBoundChatHasNoConversation_StartsOnlyItsOwn()
    {
        // Arrange
        _state.SetupConversationStartedOnFirstQuestion(OtherChat, ChatStateFactory.BeforeAnyDigest());

        // Act
        await Create(Owner, OtherChat).HandleAsync(TelegramUpdateFactory.Text(_question, OtherChat), TestContext.Current.CancellationToken);

        // Assert
        _state.Verify(s => s.TryStartAsync(OtherChat, It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()), Times.Once);
        _state.Verify(s => s.TryStartAsync(Owner, It.IsAny<ReportSnapshot>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal((OtherChat, string.Empty), (Queued().ChatId, Queued().ReportId));
    }
}
