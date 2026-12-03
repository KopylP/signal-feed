using Azure.Storage.Blobs;
using PostAgent.Chat.Answering;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.Chat.Infrastructure;

public sealed class BlobChatTurnLock(BlobServiceClient blobs, TimeProvider time, ILogger<BlobChatTurnLock> log) : IChatTurnLock
{
    // A turn may run the model with several tool calls; a message that waits longer goes back to its queue and is retried later.
    private static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(5);

    public Task<IAsyncDisposable> AcquireAsync(long chatId, CancellationToken ct) =>
        BlobLock.AcquireAsync(
            blobs.GetBlobContainerClient(StorageNames.SettingsContainer).GetBlobClient(StorageNames.ChatTurnLockBlob(chatId)), MaxWait, time, log, ct);
}
