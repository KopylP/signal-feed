namespace PostAgent.IntegrationTests.TelegramApi;

// Telegram.Bot always calls api.telegram.org; this sends the same request to the stub instead, so the adapter under test
// keeps its real client and only the address changes.
public sealed class RedirectToStubHandler(Uri stub) : DelegatingHandler(new HttpClientHandler())
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is { } uri)
        {
            request.RequestUri = new UriBuilder(uri) { Scheme = stub.Scheme, Host = stub.Host, Port = stub.Port }.Uri;
        }

        return base.SendAsync(request, cancellationToken);
    }
}
