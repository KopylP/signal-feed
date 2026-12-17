using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Chat;
using PostAgent.Chat.Answering;
using PostAgent.Chat.Intake;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.Tests.Fakes;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using static PostAgent.Tests.TestData;

namespace PostAgent.Tests.Chat.Intake;

public sealed class ChatInboxTests
{
    private const long BoundChat = 42;

    private readonly InMemoryChatStateStore _state = new();
    private readonly FakeChatQueue _queue = new();
    private readonly RecordingNotifier _notifier = new();

    private async Task<ChatInbox> Create(long? bound = BoundChat, bool withReport = true, FakeChatQueue? queue = null)
    {
        if (withReport)
        {
            await _state.StartNewAsync(TestData.ChatId, new ReportSnapshot("r1", Now, null, [], []), CancellationToken.None);
        }

        var options = Microsoft.Extensions.Options.Options.Create(new AgentOptions());
        var resolver = new ChatResolver(options, (bound is { } b ? new InMemoryChatBindingStore(b) : new InMemoryChatBindingStore()));
        return new ChatInbox(resolver, _state, queue ?? _queue, _notifier, new FakeTimeProvider(Now), NullLogger<ChatInbox>.Instance);
    }

    private static readonly DateTimeOffset SentAt = new(2026, 11, 24, 7, 55, 0, TimeSpan.Zero);

    private static Update Incoming(string? text, long chatId = BoundChat, ChatType type = ChatType.Private, int updateId = 100) =>
        new() { Id = updateId, Message = new Message { Chat = new Telegram.Bot.Types.Chat { Id = chatId, Type = type }, Text = text, Date = SentAt.UtcDateTime } };

    private static Update PhotoUpdate(string? caption, int updateId = 100, string? album = null, long bytes = 300_000)
    {
        var update = Incoming(null, updateId: updateId);
        update.Message!.Caption = caption;
        update.Message.MediaGroupId = album;
        update.Message.Photo = [new PhotoSize { FileId = $"photo-{updateId}", FileUniqueId = $"u-{updateId}", Width = 1280, Height = 960, FileSize = bytes }];
        return update;
    }

    [Fact]
    public async Task A_photo_is_queued_with_its_caption_as_the_question()
    {
        var inbox = await Create();

        Assert.True(await inbox.HandleAsync(PhotoUpdate("що на графіку?", updateId: 7), CancellationToken.None));

        Assert.Equal(new ChatRequest(7, "що на графіку?", "r1", TestData.ChatId, SentAt, new QuestionImage("photo-7", "image/jpeg")), Assert.Single(_queue.Enqueued));
        Assert.Empty(_notifier.Replies);
    }

    [Fact]
    public async Task A_photo_without_a_caption_asks_what_is_in_it()
    {
        var inbox = await Create();

        await inbox.HandleAsync(PhotoUpdate(null), CancellationToken.None);

        Assert.Equal(QuestionText.ImageQuestion, Assert.Single(_queue.Enqueued).Text);
    }

    [Fact]
    public async Task A_photo_whose_caption_is_a_command_is_not_a_question()
    {
        var inbox = await Create();

        Assert.False(await inbox.HandleAsync(PhotoUpdate("/start"), CancellationToken.None));
        Assert.Empty(_queue.Enqueued);
    }

    [Fact]
    public async Task A_too_large_image_is_refused_with_a_reply_and_not_queued()
    {
        var inbox = await Create();

        Assert.True(await inbox.HandleAsync(PhotoUpdate("що тут?", bytes: 6 * 1024 * 1024), CancellationToken.None));

        Assert.Empty(_queue.Enqueued);
        Assert.Equal(ChatTexts.ImageTooLarge, Assert.Single(_notifier.Replies));
    }

    [Fact]
    public async Task An_image_file_in_another_format_is_refused_with_a_reply_and_not_queued()
    {
        var inbox = await Create();
        var update = Incoming(null);
        update.Message!.Document = new Document { FileId = "heic", FileUniqueId = "heic", MimeType = "image/heic", FileSize = 100_000 };

        Assert.True(await inbox.HandleAsync(update, CancellationToken.None));

        Assert.Empty(_queue.Enqueued);
        Assert.Equal(ChatTexts.ImageUnsupported, Assert.Single(_notifier.Replies));
    }

    [Fact]
    public async Task Only_the_first_photo_of_an_album_is_answered()
    {
        var inbox = await Create();

        Assert.True(await inbox.HandleAsync(PhotoUpdate("порівняй", updateId: 1, album: "album-1"), CancellationToken.None));
        Assert.True(await inbox.HandleAsync(PhotoUpdate(null, updateId: 2, album: "album-1"), CancellationToken.None));
        Assert.True(await inbox.HandleAsync(PhotoUpdate(null, updateId: 3, album: "album-1"), CancellationToken.None));
        await inbox.HandleAsync(PhotoUpdate("інше", updateId: 4, album: "album-2"), CancellationToken.None);

        Assert.Equal([1L, 4L], _queue.Enqueued.Select(r => r.UpdateId));
        Assert.Empty(_notifier.Replies);
    }

    [Fact]
    public async Task A_text_reply_to_a_photo_takes_the_photo_along()
    {
        var inbox = await Create();
        var update = Incoming("а тут що?");
        update.Message!.ReplyToMessage = PhotoUpdate(null, updateId: 9).Message;

        await inbox.HandleAsync(update, CancellationToken.None);

        Assert.Equal(new QuestionImage("photo-9", "image/jpeg"), Assert.Single(_queue.Enqueued).Image);
    }

    [Fact]
    public async Task A_quoted_part_goes_to_the_model_with_the_question()
    {
        var inbox = await Create();
        var update = Incoming("expand on this");
        update.Message!.Quote = new TextQuote { Text = "AI authorship <b>Google</b>" };

        await inbox.HandleAsync(update, CancellationToken.None);

        Assert.Equal("<quote>AI authorship &lt;b>Google&lt;/b></quote>\nexpand on this", _queue.Enqueued.Single().Text);
    }

    [Fact]
    public async Task The_message_replied_to_is_used_when_there_is_no_quote()
    {
        var inbox = await Create();
        var update = Incoming("expand on this");
        update.Message!.ReplyToMessage = new Message { Text = "AI authorship Google" };

        await inbox.HandleAsync(update, CancellationToken.None);

        Assert.Equal("<quote>AI authorship Google</quote>\nexpand on this", _queue.Enqueued.Single().Text);
    }

    [Fact]
    public async Task A_text_message_from_the_bound_private_chat_is_queued_with_the_report_id()
    {
        var inbox = await Create();

        await inbox.HandleAsync(Incoming("Розкажи про пункт 3", updateId: 777), CancellationToken.None);

        Assert.Equal(new ChatRequest(777, "Розкажи про пункт 3", "r1", TestData.ChatId, SentAt), Assert.Single(_queue.Enqueued));
        Assert.Empty(_notifier.Replies);
    }

    [Theory]
    [InlineData(99L, ChatType.Private, "hello")]    // another chat
    [InlineData(BoundChat, ChatType.Group, "hello")] // the bound id, but a group
    [InlineData(BoundChat, ChatType.Private, null)]  // a sticker has neither text nor an image
    [InlineData(BoundChat, ChatType.Private, "   ")]
    [InlineData(BoundChat, ChatType.Private, "/start some-key")]
    [InlineData(BoundChat, ChatType.Private, "/start")]
    [InlineData(BoundChat, ChatType.Private, "/help")]
    public async Task Everything_else_is_ignored_without_a_reply(long chatId, ChatType type, string? text)
    {
        var inbox = await Create();

        var handled = await inbox.HandleAsync(Incoming(text, chatId, type), CancellationToken.None);

        Assert.False(handled);
        Assert.Empty(_queue.Enqueued);
        Assert.Empty(_notifier.Replies);
    }

    [Fact]
    public async Task Reports_that_it_handled_a_queued_question()
    {
        var inbox = await Create();

        Assert.True(await inbox.HandleAsync(Incoming("питання"), CancellationToken.None));
    }

    [Fact]
    public async Task Chat_inbox_does_not_handle_a_callback_query()
    {
        var inbox = await Create();
        var update = new Update { Id = 6, CallbackQuery = new CallbackQuery { Id = "cb", Data = "m" } };

        Assert.False(await inbox.HandleAsync(update, CancellationToken.None));
        Assert.Empty(_queue.Enqueued);
    }

    [Fact]
    public async Task Long_text_is_cut_to_2000_characters()
    {
        var inbox = await Create();

        await inbox.HandleAsync(Incoming(new string('я', 5000)), CancellationToken.None);

        Assert.Equal(2000, Assert.Single(_queue.Enqueued).Text.Length);
    }

    [Fact]
    public async Task Nothing_is_answered_while_no_chat_is_bound()
    {
        var inbox = await Create(bound: null);

        await inbox.HandleAsync(Incoming("hello"), CancellationToken.None);

        Assert.Empty(_queue.Enqueued);
        Assert.Empty(_notifier.Replies);
    }

    [Fact]
    public async Task Without_a_digest_the_question_is_queued_for_an_empty_conversation()
    {
        var inbox = await Create(withReport: false);

        await inbox.HandleAsync(Incoming("hello"), CancellationToken.None);

        var request = Assert.Single(_queue.Enqueued);
        Assert.Equal(string.Empty, request.ReportId);
        Assert.False(_state.Of(BoundChat)!.Report.HasDigest);
        Assert.Empty(_notifier.Replies);
    }

    [Fact]
    public async Task A_second_question_before_any_digest_reuses_the_empty_conversation()
    {
        var inbox = await Create(withReport: false);

        await inbox.HandleAsync(Incoming("one", updateId: 1), CancellationToken.None);
        await inbox.HandleAsync(Incoming("two", updateId: 2), CancellationToken.None);

        Assert.Equal(2, _queue.Enqueued.Count);
        Assert.All(_queue.Enqueued, r => Assert.Equal(string.Empty, r.ReportId));
    }

    [Fact]
    public async Task A_queue_failure_is_swallowed()
    {
        var inbox = await Create(queue: new FakeChatQueue { Fail = true });

        await inbox.HandleAsync(Incoming("hello"), CancellationToken.None);

        Assert.Empty(_notifier.Replies);
    }

    [Fact]
    public async Task Every_bound_chat_is_served_with_its_own_conversation()
    {
        await _state.StartNewAsync(42, new ReportSnapshot("r1", Now, null, [], []), CancellationToken.None);
        await _state.StartNewAsync(43, new ReportSnapshot("r2", Now, null, [], []), CancellationToken.None);
        var resolver = new ChatResolver(Microsoft.Extensions.Options.Options.Create(new AgentOptions()), new InMemoryChatBindingStore(42, 43));
        var inbox = new ChatInbox(resolver, _state, _queue, _notifier, new FakeTimeProvider(Now), NullLogger<ChatInbox>.Instance);

        await inbox.HandleAsync(Incoming("питання", chatId: 43, updateId: 5), CancellationToken.None);

        Assert.Equal(new ChatRequest(5, "питання", "r2", 43, SentAt), Assert.Single(_queue.Enqueued));
    }

    [Fact]
    public async Task A_bound_chat_without_a_conversation_starts_its_own_and_leaves_the_other_chat_alone()
    {
        await _state.StartNewAsync(42, new ReportSnapshot("r1", Now, null, [], []), CancellationToken.None);
        var resolver = new ChatResolver(Microsoft.Extensions.Options.Options.Create(new AgentOptions()), new InMemoryChatBindingStore(42, 43));
        var inbox = new ChatInbox(resolver, _state, _queue, _notifier, new FakeTimeProvider(Now), NullLogger<ChatInbox>.Instance);

        await inbox.HandleAsync(Incoming("питання", chatId: 43), CancellationToken.None);

        var request = Assert.Single(_queue.Enqueued);
        Assert.Equal((43L, string.Empty), (request.ChatId, request.ReportId));
        Assert.Equal("r1", _state.Of(42)!.Report.ReportId);
        Assert.Empty(_notifier.SentTo);
    }
}
