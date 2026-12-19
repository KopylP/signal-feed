using Microsoft.Extensions.AI;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Ai;

public sealed class ModelSelectingChatClientTests
{
    private static readonly ChatMessage[] Question = [new(ChatRole.User, "q")];

    private readonly Mock<IChatClient> _inner = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ModelSelectingChatClient Client(AgentOptions options, bool withReasoningEffort = false) =>
        new(_inner.Object, EffectiveOptionsFactory.From(options).Object, o => o.OpenAIModel, withReasoningEffort ? o => o.OpenAIReasoningEffort : null);

    [Fact]
    public async Task GetResponseAsync_WhenOwnerChangesModelBetweenCalls_SendsEachCallWithModelInForce()
    {
        // Arrange
        _inner.SetupReply();
        var effective = new Mock<IEffectiveOptions>();
        effective.SetupSequence(o => o.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OptionsFactory.Default(o => o.OpenAIModel = "gpt-5.4-nano"))
            .ReturnsAsync(OptionsFactory.Default(o => o.OpenAIModel = "gpt-6.1-sol"));
        var client = new ModelSelectingChatClient(_inner.Object, effective.Object, o => o.OpenAIModel);

        // Act
        await client.GetResponseAsync(Question, cancellationToken: Ct);
        await client.GetResponseAsync(Question, cancellationToken: Ct);

        // Assert
        Assert.Equal(["gpt-5.4-nano", "gpt-6.1-sol"], _inner.RequestOptions().Select(o => o?.ModelId));
    }

    [Fact]
    public async Task GetResponseAsync_WhenCallerPassesOptions_SendsCopyAndLeavesCallersUnchanged()
    {
        // Arrange
        _inner.SetupReply();
        var callers = new ChatOptions { MaxOutputTokens = 50 };

        // Act
        await Client(OptionsFactory.Default(o => o.OpenAIModel = "gpt-5.4-nano")).GetResponseAsync(Question, callers, Ct);

        // Assert
        Assert.Null(callers.ModelId);
        var sent = Assert.Single(_inner.RequestOptions());
        Assert.Equal("gpt-5.4-nano", sent?.ModelId);
        Assert.Equal(50, sent?.MaxOutputTokens);
    }

    [Fact]
    public async Task GetResponseAsync_WhenCallerChoseNoReasoningEffort_SendsEffortFromOptions()
    {
        // Arrange
        _inner.SetupReply();

        // Act
        await Client(OptionsFactory.Default(o => o.OpenAIReasoningEffort = "High"), withReasoningEffort: true).GetResponseAsync(Question, cancellationToken: Ct);

        // Assert
        Assert.Equal(ReasoningEffort.High, Assert.Single(_inner.RequestOptions())?.Reasoning?.Effort);
    }

    [Fact]
    public async Task GetResponseAsync_WhenCallerChoseReasoningEffort_KeepsIt()
    {
        // Arrange
        _inner.SetupReply();
        var callers = new ChatOptions { Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None } };

        // Act
        await Client(OptionsFactory.Default(o => o.OpenAIReasoningEffort = "High"), withReasoningEffort: true).GetResponseAsync(Question, callers, Ct);

        // Assert
        Assert.Equal(ReasoningEffort.None, Assert.Single(_inner.RequestOptions())?.Reasoning?.Effort);
    }

    [Fact]
    public async Task GetStreamingResponseAsync_WhenCalled_SendsModelFromOptionsAndPassesUpdatesThrough()
    {
        // Arrange
        _inner.SetupStream(new ChatResponseUpdate(ChatRole.Assistant, "a"), new ChatResponseUpdate(ChatRole.Assistant, "b"));

        // Act
        var text = await Client(OptionsFactory.Default(o => o.OpenAIModel = "gpt-5.4-nano")).GetStreamingResponseAsync(Question, cancellationToken: Ct)
            .Select(u => u.Text).ToListAsync(Ct);

        // Assert
        Assert.Equal(["a", "b"], text);
        Assert.Equal("gpt-5.4-nano", Assert.Single(_inner.RequestOptions())?.ModelId);
    }
}
