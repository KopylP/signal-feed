using Azure.Storage.Blobs;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Stats;
using PostAgent.Shared.Stats.Infrastructure;

namespace PostAgent.IntegrationTests.Shared.Stats.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobUsageStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly DateOnly Day = new(2026, 11, 24);

    private BlobContainerClient _container = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private BlobUsageStore Store() => new(azurite.CreateBlobServiceClient());

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        _container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.SettingsContainer, cancellationToken: Ct)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RecordAsync_ForSameDayAndPurpose_SumsCalls()
    {
        // Arrange
        await Store().RecordAsync(Day, "chat", 100, 10, Ct);

        // Act
        await Store().RecordAsync(Day, "chat", 50, 5, Ct);

        // Assert
        Assert.Equal([new UsageDay("2026-11-24", "chat", 2, 150, 15)], await Store().LoadAsync(Day, Day, Ct));
    }

    [Fact]
    public async Task LoadAsync_ForRange_ReturnsOnlyDaysInIt()
    {
        // Arrange
        foreach (var day in new[] { Day.AddDays(-2), Day.AddDays(-1), Day })
        {
            await Store().RecordAsync(day, "scoring", 1, 1, Ct);
        }

        // Act
        var rows = await Store().LoadAsync(Day.AddDays(-1), Day, Ct);

        // Assert
        Assert.Equal(["2026-11-23", "2026-11-24"], rows.Select(r => r.Day));
    }

    [Fact]
    public async Task RecordAsync_WhenFileIsDamaged_ReplacesIt()
    {
        // Arrange
        await _container.GetBlobClient(StorageNames.UsageBlob).UploadAsync(BinaryData.FromString("{\"broken\":"), overwrite: true, Ct);

        // Act
        await Store().RecordAsync(Day, "chat", 1, 2, Ct);

        // Assert
        Assert.Equal([new UsageDay("2026-11-24", "chat", 1, 1, 2)], await Store().LoadAsync(Day, Day, Ct));
    }
}
