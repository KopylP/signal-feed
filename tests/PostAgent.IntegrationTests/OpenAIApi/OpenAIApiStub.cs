using System.Text.Json;
using OpenAI;
using PostAgent.TestKit;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace PostAgent.IntegrationTests.OpenAIApi;

// The OpenAI Responses and Chat Completions APIs on a local WireMock server; answers come from the files in TestFiles/Responses/OpenAI
// (a .json file is a whole response, a .txt file the server-sent events of a streamed one).
public sealed class OpenAIApiStub : IDisposable
{
    private const string ResponsesPath = "/v1/responses";
    private const string ChatCompletionsPath = "/v1/chat/completions";
    private const string Scenario = "responses";

    private readonly WireMockServer _server = WireMockServer.Start();

    // The real OpenAI client, pointed at the stub.
    public OpenAIClientOptions ClientOptions() => new() { Endpoint = new Uri(_server.Urls[0] + "/v1") };

    // The calls are answered with these files in order; the last one answers every later call too.
    public void RespondInOrder(params string[] responseFiles)
    {
        for (var i = 0; i < responseFiles.Length; i++)
        {
            var mapping = _server.Given(Request.Create().WithPath(ResponsesPath).UsingPost()).InScenario(Scenario);
            if (i > 0)
            {
                mapping = mapping.WhenStateIs(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            if (i < responseFiles.Length - 1)
            {
                mapping = mapping.WillSetStateTo((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            mapping.RespondWith(Response.Create()
                .WithHeader("Content-Type", responseFiles[i].EndsWith(".txt", StringComparison.Ordinal) ? "text/event-stream" : "application/json")
                .WithBody(TestFiles.Read(responseFiles[i])));
        }
    }

    // Every call to the Chat Completions API (scoring, the digest) is answered with this file.
    public void RespondToChatCompletions(string responseFile) =>
        _server.Given(Request.Create().WithPath(ChatCompletionsPath).UsingPost())
            .RespondWith(Response.Create().WithHeader("Content-Type", "application/json").WithBody(TestFiles.Read(responseFile)));

    // The JSON bodies of the calls to the Responses API, parsed, so a test reads fields rather than escaped text.
    public IReadOnlyList<JsonElement> Requests() => RequestsTo(ResponsesPath);

    // The JSON bodies of the calls to the Chat Completions API, parsed.
    public IReadOnlyList<JsonElement> ChatCompletionRequests() => RequestsTo(ChatCompletionsPath);

    // Clears the answers, the scenario state and the recorded requests of the previous test.
    public void Reset() => _server.Reset();

    public void VerifyEveryRequestWasStubbed()
    {
        var unmatched = _server.LogEntries.Where(e => e.MappingGuid is null).Select(e => e.RequestMessage?.Path).ToList();
        if (unmatched.Count > 0)
        {
            throw new InvalidOperationException("The OpenAI stub got calls nothing was stubbed for: " + string.Join(", ", unmatched));
        }
    }

    public void Dispose() => _server.Stop();

    private List<JsonElement> RequestsTo(string path) =>
        _server.LogEntries
            .Where(e => e.RequestMessage?.Path == path)
            .Select(e => JsonDocument.Parse(e.RequestMessage?.Body ?? "{}").RootElement)
            .ToList();
}
