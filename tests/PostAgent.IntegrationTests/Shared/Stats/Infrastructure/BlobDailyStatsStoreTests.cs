using Azure.Storage.Blobs;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Stats;
using PostAgent.Shared.Stats.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Shared.Stats.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobDailyStatsStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly DateOnly Day = new(2026, 11, 23);

    private BlobContainerClient _container = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private BlobDailyStatsStore Store() => new(azurite.CreateBlobServiceClient());

    private static DailyStats Stats(DateOnly day) => DailyStatsBuilder.Build(day.ToString("yyyy-MM-dd"), [PostFactory.Scored()], 7)!;

    private Task PutAsync(string day, string json) =>
        _container.GetBlobClient(StorageNames.DailyStatsBlobName(day)).UploadAsync(BinaryData.FromString(json), overwrite: true, Ct);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        _container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.SettingsContainer, cancellationToken: Ct)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task LoadAsync_ForSavedDays_ReturnsThemInOrderAndSkipsMissingDays()
    {
        // Arrange
        var latest = Stats(Day);
        await Store().SaveAsync(Stats(Day.AddDays(-2)), Ct);
        await Store().SaveAsync(latest, Ct);

        // Act
        var days = await Store().LoadAsync(Day.AddDays(-3), Day, Ct);

        // Assert
        Assert.Equal(["2026-11-21", "2026-11-23"], days.Select(d => d.Day));
        Assert.Equivalent(latest, days[^1]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"day\":\"2026-11-22\",\"sources\":[],\"topics\":[],\"top\":[]}")]
    [InlineData("{\"day\":\"2026-11-23\"}")]
    public async Task LoadAsync_WhenFileIsDamagedOrForAnotherDay_SkipsIt(string json)
    {
        // Arrange
        await PutAsync("2026-11-23", json);

        // Act
        var days = await Store().LoadAsync(Day, Day, Ct);

        // Assert
        Assert.Empty(days);
    }

    [Fact]
    public async Task DeleteOlderThanAsync_ForCutoff_DeletesOnlyEarlierDays()
    {
        // Arrange
        await Store().SaveAsync(Stats(Day.AddDays(-1)), Ct);
        await Store().SaveAsync(Stats(Day), Ct);
        await _container.GetBlobClient(StorageNames.FeedbackBlob).UploadAsync(BinaryData.FromString("[]"), Ct);

        // Act
        var deleted = await Store().DeleteOlderThanAsync(Day, Ct);

        // Assert
        Assert.Equal(1, deleted);
        var left = await _container.GetBlobsAsync(cancellationToken: Ct).Select(b => b.Name).ToListAsync(Ct);
        Assert.Equal([StorageNames.FeedbackBlob, StorageNames.DailyStatsBlobName("2026-11-23")], left.Order());
    }
}
