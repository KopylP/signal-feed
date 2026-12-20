using System.Globalization;
using System.Net;
using PostAgent.Chat;
using PostAgent.Chat.Agent;
using PostAgent.Chat.Answering;
using PostAgent.Chat.Intake;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Chat.Answering;

public sealed class ChatProcessorTests
{
    private static readonly long Owner = TestChats.Owner;
    private static readonly long OtherChat = TestChats.Other();

    private static readonly QuestionImage Image = new(Any.String("file-"), "image/png");
    private static readonly ChatImage Downloaded = new(BinaryData.FromString(Any.String()), "image/png");

    // The owner's conversation, which already handled one update; the question and the answer are any text.
    private readonly ChatState _conversation = ChatStateFactory.Conversation();
    private readonly string _question = Any.String("питання");
    private readonly string _answer = Any.String("відповідь");
    private readonly long _updateId;

    private readonly Mock<IChatStateStore> _state = new();
    private readonly Mock<IChatAgent> _agent = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();
    private readonly Mock<IChatImages> _images = new();
    private readonly Mock<IOverridesStore> _overrides = new();
    private readonly Mock<ITelegramPanel> _panel = new();

    public ChatProcessorTests()
    {
        _updateId = Any.Except(Handled);
        _state.SetupConversation(Owner, _conversation);
        _agent.SetupAnswer(_answer);
        _images.Setup(i => i.DownloadAsync(Image, It.IsAny<CancellationToken>())).ReturnsAsync(Downloaded);
        _overrides.SetupStored(null);
    }

    private ChatProcessor Create() =>
        ChatProcessorFactory.Create(_state.Object, _agent.Object, _notifier.Object, _images.Object, _overrides.Object, _panel.Object);

    private long Handled => _conversation.ProcessedUpdateIds.Single();

    private ChatRequest Request(long? updateId = null, string? reportId = null, long? chatId = null) =>
        new(updateId ?? _updateId, _question, reportId ?? _conversation.Report.ReportId, chatId ?? Owner);

    private Task HandleAsync(ChatRequest request) => Create().HandleAsync(request, TestContext.Current.CancellationToken);

    private void VerifyNothingSent() => Assert.Empty(_notifier.Invocations);

    [Fact]
    public async Task HandleAsync_WhenAnswered_SavesConversationBeforeSendingAnswer()
    {
        // Arrange
        var order = new CallOrder();
        _state.Setup(s => s.TrySaveAsync(Owner, It.IsAny<ChatStateHandle>(), It.IsAny<ChatState>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("save")).ReturnsAsync(true);
        _notifier.Setup(n => n.SendToAsync(Owner, It.IsAny<string>(), It.IsAny<ReplyKeyboard>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("send")).Returns(Task.CompletedTask);

        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Equal(["save", "send"], order.Calls);
        Assert.Equal([(Owner, _answer)], _notifier.Replies());
        var (_, saved) = Assert.Single(_state.Saves());
        Assert.Equal([Handled, _updateId], saved.ProcessedUpdateIds);
        Assert.NotNull(saved.Session);
    }

    [Fact]
    public async Task HandleAsync_WhenAsked_GivesAgentTextAndSentAt()
    {
        // Arrange
        var request = Request() with { SentAt = TelegramUpdateFactory.SentAt };

        // Act
        await HandleAsync(request);

        // Assert
        _agent.Verify(a => a.AskAsync(Owner, It.Is<ChatState>(s => s.Report == _conversation.Report), new ChatQuestion(_question, TelegramUpdateFactory.SentAt, null),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenQuestionHasImage_DownloadsItForAgent()
    {
        // Act
        await HandleAsync(Request() with { Image = Image });

        // Assert
        Assert.Equal(Downloaded, Assert.Single(_agent.Questions()).Image);
        Assert.Equal([(Owner, _answer)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenQuestionHasNoImage_DownloadsNothing()
    {
        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Empty(_images.Invocations);
        Assert.Null(Assert.Single(_agent.Questions()).Image);
    }

    [Fact]
    public async Task HandleAsync_WhenImageCannotBeDownloaded_RepliesFailedWithoutAskingOrSaving()
    {
        // Arrange
        _images.Setup(i => i.DownloadAsync(Image, It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException(Any.String()));

        // Act
        await HandleAsync(Request() with { Image = Image });

        // Assert
        _agent.VerifyNeverAsked();
        Assert.Empty(_state.Saves());
        Assert.Equal([(Owner, ChatTexts.Failed)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenAgentOffersChoices_SendsThemAsButtons()
    {
        // Arrange
        string[] choices = [Any.String("@one"), Any.String("@two")];
        _agent.SetupReply(new ChatReply(_answer, ChatStateFactory.Session(), Choices: choices));

        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Equal([(Owner, _answer)], _notifier.Replies());
        Assert.Equal(ReplyKeyboard.Of(choices).Rows, Assert.Single(_notifier.ReplyKeyboards())?.Rows);
    }

    [Fact]
    public async Task HandleAsync_WhenAnswerHasNoChoices_TakesAwayEarlierButtons()
    {
        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Equal(ReplyKeyboard.Remove, Assert.Single(_notifier.ReplyKeyboards()));
    }

    [Fact]
    public async Task HandleAsync_WhenLongAnswerHasChoices_OnlyLastPartCarriesThem()
    {
        // Arrange
        var text = string.Join("\n\n", Enumerable.Range(0, 6).Select(_ => Any.Text(1000)));
        var choice = Any.String("@");
        _agent.SetupReply(new ChatReply(text, ChatStateFactory.Session(), Choices: [choice]));

        // Act
        await HandleAsync(Request());

        // Assert
        var keyboards = _notifier.ReplyKeyboards();
        Assert.True(keyboards.Count > 1);
        Assert.All(keyboards.SkipLast(1), Assert.Null);
        Assert.Equal([choice], keyboards[^1]?.Rows.Single());
    }

    [Fact]
    public async Task HandleAsync_WhenAnswerIsLong_SendsPartsInOrder()
    {
        // Arrange
        _agent.SetupAnswer(new string('а', 5000) + "\n\n" + new string('б', 5000));

        // Act
        await HandleAsync(Request());

        // Assert
        var parts = _notifier.Replies().Select(r => r.Html).ToList();
        Assert.True(parts.Count >= 3);
        Assert.StartsWith("а", parts[0]);
        Assert.EndsWith("б", parts[^1]);
        Assert.All(parts, part => Assert.True(part.Length <= 4096));
    }

    [Fact]
    public async Task HandleAsync_WhenReaderMemoryChanged_TellsItUnderAnswer()
    {
        // Arrange
        var notice = $"🧠 Запам'ятав: «{Any.String()}»";
        _agent.SetupReply(new ChatReply(_answer, ChatStateFactory.Session(), MemoryNotices: [notice]));

        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Equal([(Owner, WebUtility.HtmlEncode($"{_answer}\n\n{notice}"))], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenReplyClearsContext_SavesConversationWithoutSession()
    {
        // Arrange
        _agent.SetupReply(new ChatReply(_answer, ChatStateFactory.Session(), ClearsContext: true));

        // Act
        await HandleAsync(Request());

        // Assert
        var (_, saved) = Assert.Single(_state.Saves());
        Assert.Equivalent(new { Session = (object?)null, ProcessedUpdateIds = new[] { Handled, _updateId }, _conversation.Report }, saved);
        Assert.Equal([(Owner, _answer)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenUpdateWasAlreadyAnswered_DoesNothing()
    {
        // Act
        await HandleAsync(Request(updateId: Handled));

        // Assert
        _agent.VerifyNeverAsked();
        Assert.Empty(_state.Saves());
        VerifyNothingSent();
        Assert.Empty(_panel.Invocations);
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherQuestionWasSavedMeanwhile_AsksAgainAndAnswersOnce()
    {
        // Arrange
        var meanwhile = Any.Except(_updateId);
        _state.SetupChangedMeanwhile(Owner, _conversation, _conversation with { ProcessedUpdateIds = [Handled, meanwhile] });

        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Equal(2, _agent.Questions().Count);
        Assert.Equal([Handled, meanwhile, _updateId], _state.Saves()[^1].State.ProcessedUpdateIds);
        Assert.Equal([(Owner, _answer)], _notifier.Replies());
    }

    [Fact]
    public async Task HandleAsync_WhenSameUpdateWasAnsweredMeanwhile_SendsNothing()
    {
        // Arrange
        _state.SetupChangedMeanwhile(Owner, _conversation, _conversation with { ProcessedUpdateIds = [Handled, _updateId] });

        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Single(_agent.Questions());
        VerifyNothingSent();
    }

    [Fact]
    public async Task HandleAsync_WhenNewDigestArrivesDuringTurn_DropsReply()
    {
        // Arrange
        _state.SetupChangedMeanwhile(Owner, _conversation, ChatStateFactory.Conversation());

        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Single(_state.Saves());
        VerifyNothingSent();
    }

    [Fact]
    public async Task HandleAsync_WhenConversationIsDeletedDuringTurn_DropsReply()
    {
        // Arrange
        _state.SetupChangedMeanwhile(Owner, _conversation, null);

        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Single(_state.Saves());
        VerifyNothingSent();
    }

    [Fact]
    public async Task HandleAsync_WhenConversationKeepsChanging_GivesUpAfterThreeAttemptsAndSendsNothing()
    {
        // Arrange
        _state.SetupSaveConflict(Owner);

        // Act
        await HandleAsync(Request() with { Image = Image });

        // Assert
        Assert.Equal(3, _agent.Questions().Count);
        _images.Verify(i => i.DownloadAsync(Image, It.IsAny<CancellationToken>()), Times.Once);
        VerifyNothingSent();
    }

    [Fact]
    public async Task HandleAsync_WhenQuestionPredatesDigest_DropsItWithoutAsking()
    {
        // Arrange
        _state.SetupConversation(Owner, ChatStateFactory.Conversation());

        // Act
        await HandleAsync(Request(reportId: Any.String("earlier-report-")));

        // Assert
        _agent.VerifyNeverAsked();
        VerifyNothingSent();
    }

    [Fact]
    public async Task HandleAsync_WhenAskingChatHasNoConversation_DropsItEvenIfAnotherChatHasOne()
    {
        // Arrange
        _state.SetupConversation(OtherChat, null);

        // Act
        await HandleAsync(Request(chatId: OtherChat));

        // Assert
        _agent.VerifyNeverAsked();
        VerifyNothingSent();
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherChatAsks_AnswersAndSavesOnlyThatChat()
    {
        // Arrange
        var other = ChatStateFactory.Conversation();
        _state.SetupConversation(OtherChat, other);

        // Act
        await HandleAsync(Request(chatId: OtherChat, reportId: other.Report.ReportId));

        // Assert
        Assert.Equal([OtherChat], _state.Saves().Select(s => s.ChatId));
        Assert.Equal([(OtherChat, _answer)], _notifier.Replies());
    }

    public static TheoryData<Exception> ModelFailures => new()
    {
        new InvalidOperationException(Any.String()),
        new TaskCanceledException("timed out"), // the client's own timeout, while our token is not cancelled
    };

    [Theory]
    [MemberData(nameof(ModelFailures))]
    public async Task HandleAsync_WhenModelFails_RepliesFailedOnceAndSavesNothing(Exception failure)
    {
        // Arrange
        _agent.SetupFailure(failure);

        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Equal([(Owner, ChatTexts.Failed)], _notifier.Replies());
        Assert.Empty(_state.Saves());
    }

    public static TheoryData<Exception> SendFailures => new()
    {
        new HttpRequestException(Any.String()),
        new TaskCanceledException("timed out"),
    };

    [Theory]
    [MemberData(nameof(SendFailures))]
    public async Task HandleAsync_WhenSendFails_SwallowsItWithoutRetrying(Exception failure)
    {
        // Arrange
        _notifier.SetupReplyFailure(failure);

        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Single(_notifier.Replies());
        Assert.Single(_agent.Questions());
        Assert.Single(_state.Saves());
    }

    [Fact]
    public async Task HandleAsync_WhenHostStops_DoesNotSwallowCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        _agent.Setup(a => a.AskAsync(It.IsAny<long>(), It.IsAny<ChatState>(), It.IsAny<ChatQuestion>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await cts.CancelAsync();
                throw new OperationCanceledException(cts.Token);
            });

        // Act
        var act = () => Create().HandleAsync(Request(), cts.Token);

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(act);
    }

    [Fact]
    public async Task HandleAsync_WhenAgentProposesChanges_SendsProposalAfterAnswer()
    {
        // Arrange
        var size = Any.Int(1, AgentOptions.MaxDigestItems).ToString(CultureInfo.InvariantCulture);
        var updateId = Any.Except(Handled);
        _agent.SetupReply(new ChatReply(_answer, ChatStateFactory.Session(), [new SettingChange(SettingChangeKind.Set, "DigestSize", size)]));
        var order = new CallOrder();
        _notifier.Setup(n => n.SendToAsync(Owner, It.IsAny<string>(), It.IsAny<ReplyKeyboard>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("answer")).Returns(Task.CompletedTask);
        _panel.Setup(p => p.SendAsync(Owner, It.IsAny<string>(), It.IsAny<InlineKeyboard>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("proposal")).ReturnsAsync(1);

        // Act
        await HandleAsync(Request(updateId: updateId));

        // Assert
        Assert.Equal(["answer", "proposal"], order.Calls);
        _panel.Verify(p => p.SendAsync(Owner, It.Is<string>(h => h.Contains($"<b>{size}</b>")),
            It.Is<InlineKeyboard>(k => k.Rows.SelectMany(r => r).Select(b => b.Data).SequenceEqual(new[] { $"pa:{updateId}", $"pn:{updateId}" })),
            It.IsAny<CancellationToken>()), Times.Once);
        var proposal = Assert.Single(Assert.Single(_overrides.Saved()).Proposals ?? []);
        Assert.Equal((updateId.ToString(CultureInfo.InvariantCulture), Owner), (proposal.Id, proposal.ChatId));
    }

    [Fact]
    public async Task HandleAsync_WhenAnswerHasNoChanges_SendsNoProposal()
    {
        // Act
        await HandleAsync(Request());

        // Assert
        Assert.Empty(_panel.Invocations);
        Assert.Empty(_overrides.Saved());
    }
}
