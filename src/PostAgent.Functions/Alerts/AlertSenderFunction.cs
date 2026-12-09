using Microsoft.Azure.Functions.Worker;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.Alerts;

public sealed class AlertSenderFunction(AlertSender sender, ILogger<AlertSenderFunction> log)
{
    [Function(nameof(AlertSenderFunction))]
    public async Task Run([QueueTrigger(StorageNames.AlertQueue, Connection = "AzureWebJobsStorage")] string message, CancellationToken ct)
    {
        var request = AlertRequest.Parse(message);
        if (request is null)
        {
            // Retrying a message that cannot be read only ends in the poison queue.
            log.LogWarning("A malformed alert request was dropped");
            return;
        }

        await sender.SendAsync(request, ct);
    }
}
