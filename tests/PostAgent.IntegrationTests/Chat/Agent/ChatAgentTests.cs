using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Chat.Agent;
using PostAgent.IntegrationTests.OpenAIApi;
using PostAgent.Shared.Ai.Infrastructure;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;

namespace PostAgent.IntegrationTests.Chat.Agent;

// The real OpenAI client, built as in production (OpenAIClients.CreateChatClient), against the Responses API stub:
// a mock IChatClient cannot show what OpenAI is actually sent, nor catch a client that breaks on the real stream
// (a version mismatch of OpenAI and Microsoft.Extensions.AI.OpenAI once threw MissingMethodException there).
[Collection(OpenAIApiCollection.Name)]
public sealed class ChatAgentTests(OpenAIApiStub openAI) : IAsyncLifetime
{
    private static readonly long Owner = TestChats.Owner;

    private readonly RecordingDrafts _drafts = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        openAI.Reset();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private ChatAgent Agent(bool stream, Action<AgentOptions>? configure = null)
    {
        var services = new ChatToolServices(OptionsFactory.Valid(o =>
        {
            o.ChatStreamEnabled = stream;
            configure?.Invoke(o);
        }));
        var chat = OpenAIClients.CreateChatClient(services.Options, openAI.ClientOptions());
        var time = new FakeTimeProvider(TestClock.Now) { AutoAdvanceAmount = TimeSpan.FromSeconds(1) };
        return new ChatAgent(chat, services.Factory(), PromptsFactory.Default(), services.ReaderMemory,
            new ChatDraftStreams(_drafts, time, NullLogger<ChatDraftStream>.Instance), services.Effective, NullLogger<ChatAgent>.Instance);
    }

    private static ChatState Fresh() => new(ChatStateFactory.Report(), [], null);

    // Two questions, with the conversation going through the blob (JSON) between them, as in production.
    private static async Task<(ChatReply First, ChatReply Second)> AskTwiceAsync(ChatAgent agent)
    {
        var state = Fresh();
        var first = await agent.AskAsync(Owner, state, new ChatQuestion("перше"), Ct);
        Assert.True(ChatStateJson.TryRead(ChatStateJson.Write(state.WithProcessed(1, first.Session)), out var reloaded));
        var second = await agent.AskAsync(Owner, reloaded, new ChatQuestion("друге"), Ct);
        return (first, second);
    }

    private static string Raw(JsonElement request) => request.GetRawText();

    [Fact]
    public async Task AskAsync_ByDefault_CallsResponsesApiWithToolsMediumReasoningAndNothingStored()
    {
        // OpenAI rejects function tools together with reasoning on /v1/chat/completions (HTTP 400, found in production).
        // Arrange
        openAI.RespondInOrder("Responses/OpenAI/responses.answer.json");
        var agent = Agent(stream: false);

        // Act
        var reply = await agent.AskAsync(Owner, Fresh(), new ChatQuestion("питання"), Ct);

        // Assert
        Assert.Equal("Відповідь", reply.Text);
        var request = Assert.Single(openAI.Requests());
        Assert.Equal("medium", request.GetProperty("reasoning").GetProperty("effort").GetString());
        Assert.False(request.GetProperty("store").GetBoolean());
        Assert.Contains("reasoning.encrypted_content", request.GetProperty("include").EnumerateArray().Select(i => i.GetString()));
        Assert.Contains("get_post", request.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()));
        openAI.VerifyEveryRequestWasStubbed();
    }

    [Fact]
    public async Task AskAsync_WhenEffortAndOutputLimitAreSet_SendsThem()
    {
        // Arrange
        openAI.RespondInOrder("Responses/OpenAI/responses.answer.json");
        var agent = Agent(stream: false, o =>
        {
            o.ChatReasoningEffort = "None";
            o.ChatMaxOutputTokens = 1234;
        });

        // Act
        await agent.AskAsync(Owner, Fresh(), new ChatQuestion("питання"), Ct);

        // Assert
        var request = Assert.Single(openAI.Requests());
        Assert.Equal("none", request.GetProperty("reasoning").GetProperty("effort").GetString());
        Assert.Equal(1234, request.GetProperty("max_output_tokens").GetInt32());
    }

    [Fact]
    public async Task AskAsync_WhenQuestionHasImage_SendsItAsInputImageOfInlineData()
    {
        // Inline data, never a link: a Bot API file link carries the bot token (ADR-0030).
        // Arrange
        openAI.RespondInOrder("Responses/OpenAI/responses.answer.json");
        var agent = Agent(stream: false);
        var image = new ChatImage(BinaryData.FromBytes([1, 2, 3]), "image/png");

        // Act
        await agent.AskAsync(Owner, Fresh(), new ChatQuestion("що тут?", Image: image), Ct);

        // Assert
        var body = Raw(Assert.Single(openAI.Requests()));
        Assert.Contains("\"input_image\"", body);
        Assert.Contains("data:image/png;base64,AQID", body);
    }

    [Theory]
    [InlineData(false, "responses.reasoning-tool-call.json", "responses.first-answer.json", "responses.second-answer.json")]
    [InlineData(true, "responses.stream.reasoning-tool-call.txt", "responses.stream.first-answer.txt", "responses.stream.second-answer.txt")]
    public async Task AskAsync_AfterToolCall_SendsHiddenReasoningAndToolResultBackInTurnAndNextQuestion(bool stream, string toolCall, string firstAnswer, string secondAnswer)
    {
        // With nothing stored at OpenAI, a function call must be followed by its reasoning item, in the same turn and after
        // the round trip through the blob; OpenAI answers HTTP 400 otherwise.
        // Arrange
        openAI.RespondInOrder("Responses/OpenAI/" + toolCall, "Responses/OpenAI/" + firstAnswer, "Responses/OpenAI/" + secondAnswer);
        var agent = Agent(stream);

        // Act
        var (first, second) = await AskTwiceAsync(agent);

        // Assert
        Assert.Equal("Перша відповідь", first.Text);
        Assert.Equal("Друга відповідь", second.Text);
        var requests = openAI.Requests();
        Assert.Equal(3, requests.Count);
        Assert.All(requests, r => Assert.Equal(stream, r.TryGetProperty("stream", out var s) && s.GetBoolean()));
        Assert.All(requests.Skip(1), r =>
        {
            Assert.Contains("ENC-1", Raw(r));
            Assert.Contains("function_call_output", Raw(r));
        });
    }

    [Theory]
    [InlineData(false, "responses.reasoning-preamble-tool-call.json", "responses.first-answer.json")]
    [InlineData(true, "responses.stream.reasoning-preamble-tool-call.txt", "responses.stream.first-answer.txt")]
    public async Task AskAsync_WhenModelSpeaksBeforeToolCall_JoinsBothMessagesInReply(bool stream, string toolCall, string answer)
    {
        // Arrange
        openAI.RespondInOrder("Responses/OpenAI/" + toolCall, "Responses/OpenAI/" + answer);
        var agent = Agent(stream);

        // Act
        var reply = await agent.AskAsync(Owner, Fresh(), new ChatQuestion("перше"), Ct);

        // Assert
        Assert.Equal("Зараз гляну.\nПерша відповідь", reply.Text);
    }

    [Fact]
    public async Task AskAsync_WhenStreaming_GrowsDraftTowardsAnswerKeepingJoinBetweenMessages()
    {
        // Arrange
        openAI.RespondInOrder("Responses/OpenAI/responses.stream.reasoning-preamble-tool-call.txt", "Responses/OpenAI/responses.stream.first-answer.txt");
        var agent = Agent(stream: true);

        // Act
        var reply = await agent.AskAsync(Owner, Fresh(), new ChatQuestion("перше"), Ct);

        // Assert
        var texts = _drafts.Sent.Where(d => d.DraftId == _drafts.Sent[0].DraftId).Select(d => d.Text).ToList();
        Assert.Equal(ChatDraftStream.Placeholder, texts[0]);
        var previews = texts.Where(t => t != ChatDraftStream.Placeholder).ToList();
        Assert.NotEmpty(previews);
        Assert.All(previews, t => Assert.True(t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length >= ChatDraftStream.MinWords, t));
        Assert.Contains(previews, t => t.StartsWith("Зараз гляну.\nПерша", StringComparison.Ordinal));
        Assert.All(previews, t => Assert.StartsWith(t.TrimEnd(), reply.Text, StringComparison.Ordinal));
    }

    // The drafts the agent streams to Telegram; their Bot API adapter is tested in TelegramChatDraftsTests.
    private sealed class RecordingDrafts : IChatDrafts
    {
        public List<(long ChatId, long DraftId, string Text)> Sent { get; } = [];

        public Task SendAsync(long chatId, long draftId, string text, CancellationToken ct)
        {
            Sent.Add((chatId, draftId, text));
            return Task.CompletedTask;
        }
    }
}
