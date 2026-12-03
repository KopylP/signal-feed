using Azure.Storage.Blobs;
using Microsoft.Extensions.Options;
using PostAgent.Shared.Settings;
using PostAgent.Shared.TelegramSession;

namespace PostAgent.Collecting.Infrastructure.Telegram;

public sealed class TelegramSourceReaderFactory(
    IOptions<AgentOptions> options,
    BlobServiceClient blobs,
    ISessionCipher cipher,
    ChannelPeers peers,
    TimeProvider time,
    ILogger<TelegramSourceReader> log) : ISourceReaderFactory
{
    public ISourceReader Open() => new TelegramSourceReader(options, blobs, cipher, peers, time, log);
}
