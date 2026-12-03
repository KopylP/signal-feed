using System.Runtime.CompilerServices;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Options;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;
using PostAgent.Shared.TelegramSession;
using TL;
using WTelegram;

namespace PostAgent.Collecting.Infrastructure.Telegram;

public sealed class TelegramSourceReader(
    IOptions<AgentOptions> options,
    BlobServiceClient blobs,
    ISessionCipher cipher,
    ChannelPeers peers,
    TimeProvider time,
    ILogger<TelegramSourceReader> log) : ISourceReader
{
    private const int PageSize = 100;
    private const int FloodRetryThresholdSeconds = 60;

    private Client? _client;
    private BlobSessionStream? _session;

    public async Task<SourceBatch> ReadAsync(string username, int lastPostId, CancellationToken ct)
    {
        try
        {
            return await ReadSourceAsync(username, lastPostId, ct);
        }
        catch (RpcException ex) when (ex.Message.StartsWith("FLOOD_WAIT", StringComparison.Ordinal))
        {
            throw new SourceThrottledException(ex.Message, ex);
        }
    }

    private async Task<SourceBatch> ReadSourceAsync(string username, int lastPostId, CancellationToken ct)
    {
        var client = _client ??= await ConnectAsync(ct);
        var channel = await FindChannelAsync(client, username, ct);

        var source = new SourceInfo(username, channel.IsGroup ? SourceType.Group : SourceType.Channel);
        var (messages, newestId) = await ReadNewMessagesAsync(client, channel, source.Type, lastPostId, ct);
        // The cursor moves past messages older than the read window too, so the next run does not page through them again.
        return new SourceBatch(source, messages, Math.Max(lastPostId, newestId));
    }

    // Telegram limits Contacts_ResolveUsername hard, so it runs only for a new source or when the saved peer no longer leads to a channel
    // with this username (deleted, made private, renamed). Channels_GetChannels with the saved peer is an ordinary call.
    private async Task<Channel> FindChannelAsync(Client client, string username, CancellationToken ct)
    {
        if (await peers.FindAsync(username, ct) is { } saved && await TryGetSavedAsync(client, saved, username) is { } channel)
        {
            return channel;
        }

        var resolved = await ResolveChannelAsync(client, username);
        await TrySavePeerAsync(username, ChannelPeer.Of(resolved), ct);
        return resolved;
    }

    private async Task<Channel?> TryGetSavedAsync(Client client, ChannelPeer saved, string username)
    {
        try
        {
            var found = await client.Channels_GetChannels(saved.ToInputChannel());
            if (found.chats.GetValueOrDefault(saved.Id) is Channel channel && channel.ActiveUsernames.Contains(username, StringComparer.OrdinalIgnoreCase))
            {
                return channel;
            }
        }
        catch (RpcException ex) when (ex.Code == 400)
        {
            // CHANNEL_INVALID, CHANNEL_PRIVATE and the like: the saved peer no longer works. A FLOOD_WAIT (420) is not caught here.
        }

        log.LogInformation("@{Source}: the saved channel is gone or no longer has this username, resolving it again", username);
        return null;
    }

    private static async Task<Channel> ResolveChannelAsync(Client client, string username)
    {
        var resolved = await client.Contacts_ResolveUsername(username);
        return resolved.Chat as Channel
               ?? throw new InvalidOperationException($"@{username} is not a channel or a public group.");
    }

    // The source is already resolved for this run; a failed save only means the next run resolves it again.
    private async Task TrySavePeerAsync(string username, ChannelPeer peer, CancellationToken ct)
    {
        try
        {
            await peers.SaveAsync(username, peer, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "The channel of @{Source} could not be saved", username);
        }
    }

    private async Task<(List<TgMessage> Messages, int NewestId)> ReadNewMessagesAsync(
        Client client, Channel channel, SourceType type, int lastPostId, CancellationToken ct)
    {
        var cutoff = ReadWindow.Start(lastPostId, time.GetUtcNow(), options.Value).UtcDateTime;

        var messages = new List<TgMessage>();
        await foreach (var page in ReadPagesAsync(client, channel, lastPostId, ct))
        {
            messages.AddRange(page.Messages.Select(m => TgMessageMapper.Map(m, page, type)));
            if (OldestDate(page) < cutoff)
            {
                break;
            }
        }

        var newestId = messages.Count == 0 ? 0 : messages.Max(m => m.Id);
        return (messages.Where(m => m.Date.UtcDateTime >= cutoff).ToList(), newestId);
    }

    private static async IAsyncEnumerable<Messages_MessagesBase> ReadPagesAsync(
        Client client, Channel channel, int minId, [EnumeratorCancellation] CancellationToken ct)
    {
        var offsetId = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var page = await client.Messages_GetHistory(channel, offset_id: offsetId, limit: PageSize, min_id: minId);
            if (page.Messages is not { Length: > 0 } messages)
            {
                yield break;
            }

            yield return page;
            offsetId = messages.Min(m => m.ID);
        }
    }

    private static DateTime OldestDate(Messages_MessagesBase page) =>
        page.Messages.Where(m => m.Date != default).Select(m => m.Date).DefaultIfEmpty(DateTime.MaxValue).Min();

    private async Task<Client> ConnectAsync(CancellationToken ct)
    {
        var container = blobs.GetBlobContainerClient(options.Value.SessionBlobContainer);
        _session = await BlobSessionStream.LoadAsync(container, cipher, ct);
        if (_session.WasUnencrypted)
        {
            log.LogWarning("The Telegram session was stored in clear; it is now encrypted with SessionKeyId");
        }

        var client = new Client(ConfigValue, _session) { FloodRetryThreshold = FloodRetryThresholdSeconds };
        await client.LoginUserIfNeeded();
        return client;
    }

    private string? ConfigValue(string what) => what switch
    {
        "api_id" => options.Value.TelegramApiId.ToString(),
        "api_hash" => options.Value.TelegramApiHash,
        // Whoever signed in owns the session: without this WTelegram compares the account's phone with "phone_number"
        // and logs the session out on a mismatch, which would throw away a sign-in made with another number.
        "user_id" => "-1",
        // Asked only when the session is no longer signed in. The collector never asks Telegram for a code itself.
        "phone_number" or "verification_code" or "password" => throw new InvalidOperationException("Telegram session is expired. Send /login to the bot (or run TgLogin)."),
        _ => null,
    };

    public void Dispose()
    {
        _client?.Dispose();
        _session?.Dispose();
    }
}
