using Azure.Data.Tables;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.Collecting.Infrastructure.Telegram;

// The saved peer of each source, in the source's ChannelState row, so it is forgotten together with the source.
public sealed class ChannelPeers(TableServiceClient tables)
{
    private readonly TableClient _table = tables.GetTableClient(StorageNames.CursorsTable);

    public async Task<ChannelPeer?> FindAsync(string username, CancellationToken ct)
    {
        var row = await _table.GetEntityIfExistsAsync<TableEntity>(
            ChannelStateRow.Partition, username, [ChannelStateRow.ChannelId, ChannelStateRow.ChannelAccessHash], ct);
        return row.HasValue && row.Value?.GetInt64(ChannelStateRow.ChannelId) is { } id && row.Value.GetInt64(ChannelStateRow.ChannelAccessHash) is { } hash
            ? new ChannelPeer(id, hash)
            : null;
    }

    public Task SaveAsync(string username, ChannelPeer peer, CancellationToken ct) =>
        _table.UpsertEntityAsync(
            new TableEntity(ChannelStateRow.Partition, username) { [ChannelStateRow.ChannelId] = peer.Id, [ChannelStateRow.ChannelAccessHash] = peer.AccessHash },
            TableUpdateMode.Merge,
            ct);
}
