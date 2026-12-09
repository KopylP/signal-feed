using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Alerts;
using PostAgent.Tests.Fakes;

namespace PostAgent.Tests.Alerts;

public sealed class AlertSenderFunctionTests
{
    private readonly RecordingNotifier _notifier = new();

    private AlertSenderFunction Create() =>
        new(new AlertSender(new InMemoryPostRepository(), _notifier, NullLogger<AlertSender>.Instance), NullLogger<AlertSenderFunction>.Instance);

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{"Kind":"Group"}""")]
    [InlineData("""{"Kind":"Unknown","Posts":[]}""")]
    public async Task A_malformed_message_is_dropped_without_throwing_so_it_is_not_retried(string message)
    {
        await Create().Run(message, CancellationToken.None);

        Assert.Empty(_notifier.Sent);
    }
}
