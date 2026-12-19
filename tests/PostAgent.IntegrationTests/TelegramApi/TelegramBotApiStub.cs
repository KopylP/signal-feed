using WireMock.Server;

namespace PostAgent.IntegrationTests.TelegramApi;

// A Bot API on a local WireMock server; answers come from the JSON files in TestFiles/Responses/Telegram.
public sealed class TelegramBotApiStub : IDisposable
{
    // A token of the Bot API's shape; the stub accepts any.
    public const string Token = "123456:TEST";

    private readonly WireMockServer _server = WireMockServer.Start();

    public StubbedMethod SendMessage => new(_server, "sendMessage");

    public HttpClient CreateHttpClient() => new(new RedirectToStubHandler(new Uri(_server.Urls[0])));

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
