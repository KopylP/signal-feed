using Microsoft.Extensions.AI;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Settings;
using PostAgent.Tests.Fakes;

namespace PostAgent.Tests.Shared.Ai;

public sealed class ModelSelectingChatClientTests
{
    private static readonly ChatMessage[] Question = [new(ChatRole.User, "q")];

    [Fact]
    public async Task Sets_the_model_id_from_the_effective_options_on_every_call()
    {
        var inner = new FakeChatClient("{}");
        var effective = new FakeEffectiveOptions(TestData.Options(o => o.OpenAIModel = "gpt-5.4-nano"));
        var client = new ModelSelectingChatClient(inner, effective, o => o.OpenAIModel);

        await client.GetResponseAsync(Question);
        Assert.Equal("gpt-5.4-nano", inner.Options?.ModelId);

        effective.Current = TestData.Options(o => o.OpenAIModel = "gpt-6.1-sol");
        await client.GetResponseAsync(Question);
        Assert.Equal("gpt-6.1-sol", inner.Options?.ModelId);
    }

    [Fact]
    public async Task Does_not_change_the_callers_options_object()
    {
        var inner = new FakeChatClient("{}");
        var client = new ModelSelectingChatClient(inner, new FakeEffectiveOptions(TestData.Options()), o => o.OpenAIChatModel);
        var callers = new ChatOptions { MaxOutputTokens = 50 };

        await client.GetResponseAsync(Question, callers);

        Assert.Null(callers.ModelId);
        Assert.Equal(50, inner.Options?.MaxOutputTokens);
        Assert.Equal(TestData.Options().OpenAIChatModel, inner.Options?.ModelId);
    }

    [Fact]
    public async Task Sets_the_reasoning_effort_from_the_effective_options_when_the_caller_chose_none()
    {
        var inner = new FakeChatClient("{}");
        var effective = new FakeEffectiveOptions(TestData.Options(o => o.OpenAIReasoningEffort = "High"));
        var client = new ModelSelectingChatClient(inner, effective, o => o.OpenAIModel, o => o.OpenAIReasoningEffort);

        await client.GetResponseAsync(Question);

        Assert.Equal(ReasoningEffort.High, inner.Options?.Reasoning?.Effort);
    }

    [Fact]
    public async Task Keeps_the_reasoning_effort_the_caller_chose()
    {
        var inner = new FakeChatClient("{}");
        var client = new ModelSelectingChatClient(inner, new FakeEffectiveOptions(TestData.Options()), o => o.OpenAIModel, o => o.OpenAIReasoningEffort);

        await client.GetResponseAsync(Question, new ChatOptions { Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None } });

        Assert.Equal(ReasoningEffort.None, inner.Options?.Reasoning?.Effort);
    }
}
