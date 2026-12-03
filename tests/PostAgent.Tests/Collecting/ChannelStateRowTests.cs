using Azure.Data.Tables;
using PostAgent.Collecting.Infrastructure;
using PostAgent.Collecting.Infrastructure.Telegram;
using PostAgent.Shared.Infrastructure;
using PostAgent.Tests.Fakes;

namespace PostAgent.Tests.Collecting;

// SourceCursors, SourceThrottles and ChannelPeers write the same row of a source; none of them may lose another one's columns.
public class ChannelStateRowTests
{
    private readonly FakeTableServiceClient _tables = new();

    [Fact]
    public async Task Moving_the_cursor_keeps_the_saved_channel()
    {
        var peers = new ChannelPeers(_tables);
        await peers.SaveAsync("news", new ChannelPeer(7, 99), CancellationToken.None);

        await new SourceCursors(_tables).SetLastPostIdAsync("news", 42, CancellationToken.None);

        Assert.Equal(new ChannelPeer(7, 99), await peers.FindAsync("news", CancellationToken.None));
        Assert.Equal(42, await new SourceCursors(_tables).GetLastPostIdAsync("news", CancellationToken.None));
    }

    [Fact]
    public async Task Saving_the_channel_keeps_the_cursor()
    {
        var cursors = new SourceCursors(_tables);
        await cursors.SetLastPostIdAsync("news", 42, CancellationToken.None);

        await new ChannelPeers(_tables).SaveAsync("news", new ChannelPeer(7, 99), CancellationToken.None);

        Assert.Equal(42, await cursors.GetLastPostIdAsync("news", CancellationToken.None));
    }

    [Fact]
    public async Task A_source_without_a_saved_channel_has_none()
    {
        await new SourceCursors(_tables).SetLastPostIdAsync("news", 42, CancellationToken.None);

        Assert.Null(await new ChannelPeers(_tables).FindAsync("news", CancellationToken.None));
    }

    [Fact]
    public async Task Counts_throttled_runs_in_a_row_and_starts_again_when_the_cursor_moves()
    {
        var throttles = new SourceThrottles(_tables);
        await throttles.RecordAsync("news", CancellationToken.None);
        Assert.Equal(2, await throttles.RecordAsync("news", CancellationToken.None));

        await new SourceCursors(_tables).SetLastPostIdAsync("news", 42, CancellationToken.None);

        Assert.Equal(1, await throttles.RecordAsync("news", CancellationToken.None));
    }

    [Fact]
    public async Task Forgetting_a_source_forgets_its_channel_too()
    {
        var peers = new ChannelPeers(_tables);
        await peers.SaveAsync("removed", new ChannelPeer(7, 99), CancellationToken.None);

        await new SourceCursors(_tables).DeleteExceptAsync(["kept"], CancellationToken.None);

        Assert.Null(await peers.FindAsync("removed", CancellationToken.None));
        Assert.Empty(_tables.Table(StorageNames.CursorsTable).RowKeys);
    }
}
