using Azure.Data.Tables;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.Collecting.Infrastructure;

// Only the collector writes it, under the session lock, so a read and a write need no ETag.
public sealed class SourceThrottles(TableServiceClient tables) : ISourceThrottles
{
    private readonly TableClient _table = tables.GetTableClient(StorageNames.CursorsTable);

    public async Task<int> RecordAsync(string username, CancellationToken ct)
    {
        var row = await _table.GetEntityIfExistsAsync<TableEntity>(ChannelStateRow.Partition, username, [ChannelStateRow.ThrottledRuns], ct);
        var runs = (row.HasValue ? row.Value?.GetInt32(ChannelStateRow.ThrottledRuns) ?? 0 : 0) + 1;

        await _table.UpsertEntityAsync(new TableEntity(ChannelStateRow.Partition, username) { [ChannelStateRow.ThrottledRuns] = runs }, TableUpdateMode.Merge, ct);
        return runs;
    }
}
