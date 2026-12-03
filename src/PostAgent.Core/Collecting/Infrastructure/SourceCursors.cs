using Azure.Data.Tables;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.Collecting.Infrastructure;

public sealed class SourceCursors(TableServiceClient tables) : ISourceCursors
{
    private readonly TableClient _table = tables.GetTableClient(StorageNames.CursorsTable);

    public async Task<int> GetLastPostIdAsync(string username, CancellationToken ct)
    {
        var row = await _table.GetEntityIfExistsAsync<TableEntity>(ChannelStateRow.Partition, username, [ChannelStateRow.LastPostId], ct);
        // On a missing row, Value throws instead of returning null, so check HasValue first.
        return row.HasValue ? row.Value?.GetInt32(ChannelStateRow.LastPostId) ?? 0 : 0;
    }

    // A cursor moves only after a successful collection, so the same write ends a run of throttled collections (ISourceThrottles).
    public Task SetLastPostIdAsync(string username, int lastPostId, CancellationToken ct) =>
        _table.UpsertEntityAsync(
            new TableEntity(ChannelStateRow.Partition, username) { [ChannelStateRow.LastPostId] = lastPostId, [ChannelStateRow.ThrottledRuns] = 0 },
            TableUpdateMode.Merge,
            ct);

    public async Task DeleteExceptAsync(IReadOnlyCollection<string> keep, CancellationToken ct)
    {
        var stale = new List<string>();
        await foreach (var row in _table.QueryAsync<TableEntity>($"PartitionKey eq '{ChannelStateRow.Partition}'", select: ["RowKey"], cancellationToken: ct))
        {
            if (!keep.Contains(row.RowKey))
            {
                stale.Add(row.RowKey);
            }
        }

        foreach (var username in stale)
        {
            await _table.DeleteEntityAsync(ChannelStateRow.Partition, username, cancellationToken: ct);
        }
    }
}
