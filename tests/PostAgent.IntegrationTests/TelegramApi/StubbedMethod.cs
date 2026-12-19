using System.Net;
using System.Text.Json;
using PostAgent.TestKit;
using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace PostAgent.IntegrationTests.TelegramApi;

// One Bot API method of the stub: what it answers, and the requests it got, in order.
public sealed class StubbedMethod(WireMockServer server, string method, long? chatId = null)
{
    // An answer for one chat wins over the answer for every chat.
    private const int ForOneChat = 1;
    private const int ForEveryChat = 10;

    public StubbedMethod ForChat(long id) => new(server, method, id);

    public void Responds(string responseFile, HttpStatusCode status = HttpStatusCode.OK)
    {
        var request = Request.Create().WithPath(new WildcardMatcher($"/bot*/{method}")).UsingPost();
        if (chatId is { } id)
        {
            request = request.WithBody(new JsonPartialMatcher($$"""{"chat_id":{{id}}}"""));
        }

        server.Given(request)
            .AtPriority(chatId is null ? ForEveryChat : ForOneChat)
            .RespondWith(Response.Create()
                .WithStatusCode(status)
                .WithHeader("Content-Type", "application/json")
                .WithBody(TestFiles.Read(responseFile)));
    }

    // The JSON bodies of the calls to this method, parsed, so a test reads fields rather than escaped text.
    public IReadOnlyList<JsonElement> Requests() =>
        server.LogEntries
            .Where(e => e.RequestMessage?.Path.EndsWith("/" + method, StringComparison.Ordinal) == true)
            .Select(e => JsonDocument.Parse(e.RequestMessage?.Body ?? "{}").RootElement)
            .ToList();

    public IReadOnlyList<long> ChatIds() => Requests().Select(r => r.GetProperty("chat_id").GetInt64()).ToList();
}
