using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using Microsoft.Extensions.AI;
using OpenAI;
using PostAgent.Shared.Ai;
using PostAgent.Tests.Fakes;

namespace PostAgent.Tests.Shared.Ai;

// The real OpenAI client over a recording HTTP handler: only the request body shows whether the effort and the limit reach OpenAI.
public sealed class ScoringModelRequestTests
{
    private const string Completion =
        """{"id":"chatcmpl_1","object":"chat.completion","created":1,"model":"gpt-5.4-nano","choices":[{"index":0,"message":{"role":"assistant","content":"{\"value\":1}"},"finish_reason":"stop"}]}""";

    private sealed record Answer(int Value);

    [Fact]
    public async Task The_scoring_request_carries_the_reasoning_effort_and_the_output_limit()
    {
        var handler = new RecordingHandler();
        var settings = TestData.Options(o =>
        {
            o.OpenAIApiKey = "key";
            o.OpenAIReasoningEffort = "low";
        });
        // The same construction as production (AiServices.AddAi), with only the transport replaced.
        var chat = new ModelSelectingChatClient(
            AiServices.CreateScoringClient(settings, new OpenAIClientOptions { Transport = new HttpClientPipelineTransport(new HttpClient(handler)) }),
            new FakeEffectiveOptions(settings),
            o => o.OpenAIModel,
            o => o.OpenAIReasoningEffort);

        var answer = await chat.AskAsync<Answer>("system", "user", 1234, CancellationToken.None);

        Assert.Equal(1, answer.Value);
        Assert.EndsWith("/chat/completions", handler.Path);
        Assert.Contains("\"reasoning_effort\":\"low\"", handler.Body);
        Assert.Contains("\"max_completion_tokens\":1234", handler.Body);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public string Body { get; private set; } = string.Empty;

        public string Path { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Path = request.RequestUri?.AbsolutePath ?? string.Empty;
            Body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Completion, Encoding.UTF8, "application/json") };
        }
    }
}
