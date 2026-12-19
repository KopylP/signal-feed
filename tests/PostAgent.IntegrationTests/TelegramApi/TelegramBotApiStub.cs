using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace PostAgent.IntegrationTests.TelegramApi;

// A Bot API on a local WireMock server; answers come from the JSON files in TestFiles/Responses/Telegram.
public sealed class TelegramBotApiStub : IDisposable
{
    // A token of the Bot API's shape; the stub accepts any.
    public const string Token = "123456:TEST";

    private readonly WireMockServer _server = WireMockServer.Start();

    public StubbedMethod SendMessage => new(_server, "sendMessage");

    public StubbedMethod SendMessageDraft => new(_server, "sendMessageDraft");

    public StubbedMethod GetFile => new(_server, "getFile");

    public StubbedMethod EditMessageText => new(_server, "editMessageText");

    public StubbedMethod AnswerCallbackQuery => new(_server, "answerCallbackQuery");

    // A file the Bot API serves for download, at the file_path a getFile answer gave.
    public void ServesFile(string filePath, byte[] content) =>
        _server.Given(Request.Create().WithPath(new WildcardMatcher($"/file/bot*/{filePath}")).UsingGet())
            .RespondWith(Response.Create().WithHeader("Content-Type", "application/octet-stream").WithBody(content));

    // The paths of the file downloads, in order.
    public IReadOnlyList<string> Downloads() =>
        _server.LogEntries.Select(e => e.RequestMessage?.Path ?? string.Empty).Where(p => p.StartsWith("/file/", StringComparison.Ordinal)).ToList();

    public HttpClient CreateHttpClient() => new(CreateHandler());

    // The primary handler for a client the host builds (IHttpClientFactory), so its resilience pipeline runs as in production.
    public HttpMessageHandler CreateHandler() => new RedirectToStubHandler(new Uri(_server.Urls[0]));

    // Clears the answers and the recorded requests of the previous test.
    public void Reset() => _server.Reset();

    // An unstubbed call gets WireMock's 404, which the code would take for a Telegram failure: fail the test instead.
    public void VerifyEveryRequestWasStubbed()
    {
        var unmatched = _server.LogEntries.Where(e => e.MappingGuid is null).Select(e => e.RequestMessage?.Path).ToList();
        if (unmatched.Count > 0)
        {
            throw new InvalidOperationException("The Bot API stub got calls nothing was stubbed for: " + string.Join(", ", unmatched));
        }
    }

    public void Dispose() => _server.Stop();
}
