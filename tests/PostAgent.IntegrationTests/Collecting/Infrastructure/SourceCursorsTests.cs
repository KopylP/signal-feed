using Azure.Data.Tables;
using PostAgent.Collecting.Infrastructure;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.IntegrationTests.Collecting.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class SourceCursorsTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly TableServiceClient _tables = azurite.CreateTableServiceClient();

    private TableClient Table => _tables.GetTableClient(StorageNames.CursorsTable);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(TestContext.Current.CancellationToken);
        await Table.CreateAsync(TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task GetLastPostIdAsync_WhenSourceHasNoCursor_ReturnsZero()
    {
        // Act
        var lastPostId = await new SourceCursors(_tables).GetLastPostIdAsync("badseo", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(0, lastPostId);
    }

    [Fact]
    public async Task GetLastPostIdAsync_WhenCursorIsStored_ReturnsIt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Table.AddEntityAsync(new TableEntity("source", "badseo") { ["LastPostId"] = 42 }, ct);

        // Act
        var lastPostId = await new SourceCursors(_tables).GetLastPostIdAsync("badseo", ct);

        // Assert
        Assert.Equal(42, lastPostId);
    }

    [Fact]
    public async Task SetLastPostIdAsync_WhenCursorExists_ReplacesIt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var cursors = new SourceCursors(_tables);
        await cursors.SetLastPostIdAsync("badseo", 7, ct);

        // Act
        await cursors.SetLastPostIdAsync("badseo", 9, ct);

        // Assert
        var stored = await Table.GetEntityAsync<TableEntity>("source", "badseo", cancellationToken: ct);
        Assert.Equal(9, stored.Value.GetInt32("LastPostId"));
    }

    [Fact]
    public async Task DeleteExceptAsync_WhenSourcesAreNotKept_DeletesTheirCursorsOnly()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Table.AddEntityAsync(new TableEntity("source", "kept") { ["LastPostId"] = 1 }, ct);
        await Table.AddEntityAsync(new TableEntity("source", "removed") { ["LastPostId"] = 2 }, ct);

        // Act
        await new SourceCursors(_tables).DeleteExceptAsync(["kept"], ct);

        // Assert
        var rowKeys = await Table.QueryAsync<TableEntity>(cancellationToken: ct).Select(e => e.RowKey).ToListAsync(ct);
        Assert.Equal(["kept"], rowKeys);
    }
}
