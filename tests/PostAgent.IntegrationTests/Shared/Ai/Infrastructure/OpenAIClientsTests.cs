using PostAgent.IntegrationTests.OpenAIApi;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Ai.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Shared.Ai.Infrastructure;

// The real scoring client against the Chat Completions stub: only the request body shows whether the effort and the limit reach OpenAI.
[Collection(OpenAIApiCollection.Name)]
public sealed class OpenAIClientsTests(OpenAIApiStub openAI) : IAsyncLifetime
{
    private sealed record Answer(int Value);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        openAI.Reset();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreateScoringClient_WhenModelIsSelectedWithReasoningEffort_SendsEffortAndOutputLimit()
    {
        // Arrange
        openAI.RespondToChatCompletions("Responses/OpenAI/chat-completion.value.json");
        var settings = OptionsFactory.Valid(o =>
        {
            o.OpenAIModel = "gpt-5.4-nano";
            o.OpenAIReasoningEffort = "low";
        });
        // Wrapped as AiServices.AddAi wraps it.
        var chat = new ModelSelectingChatClient(
            OpenAIClients.CreateScoringClient(settings, openAI.ClientOptions()), EffectiveOptionsFactory.From(settings).Object, o => o.OpenAIModel, o => o.OpenAIReasoningEffort);

        // Act
        var answer = await chat.AskAsync<Answer>("system", "user", 1234, Ct);

        // Assert
        Assert.Equal(1, answer.Value);
        var request = Assert.Single(openAI.ChatCompletionRequests());
        Assert.Equal("gpt-5.4-nano", request.GetProperty("model").GetString());
        Assert.Equal("low", request.GetProperty("reasoning_effort").GetString());
        Assert.Equal(1234, request.GetProperty("max_completion_tokens").GetInt32());
        openAI.VerifyEveryRequestWasStubbed();
    }
}
