using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Alerts.Infrastructure;
using PostAgent.Deduplication.Infrastructure;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Deduplication.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobDeduplicationLockTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly BlobServiceClient _blobs = azurite.CreateBlobServiceClient();
    private readonly FakeTimeProvider _time = new(TestClock.Now);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(TestContext.Current.CancellationToken);
        await _blobs.CreateBlobContainerAsync(StorageNames.SettingsContainer, cancellationToken: TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private BlobDeduplicationLock CreateLock() => new(_blobs, _time, NullLogger<BlobDeduplicationLock>.Instance);

    [Fact]
    public async Task AcquireAsync_WhenLockIsFree_LeasesDeduplicationLockBlob()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        await using var held = await CreateLock().AcquireAsync(ct);

        // Assert
        var blob = _blobs.GetBlobContainerClient(StorageNames.SettingsContainer).GetBlobClient(StorageNames.DeduplicationLockBlob);
        Assert.Equal(LeaseState.Leased, (await blob.GetPropertiesAsync(cancellationToken: ct)).Value.LeaseState);
    }

    [Fact]
    public async Task AcquireAsync_WhenAlertDecisionHoldsItsLock_DoesNotWait()
    {
        // Arrange: the two stages lock different blobs, so a long alert decision never holds deduplication back
        var ct = TestContext.Current.CancellationToken;
        await using var alertHeld = await new BlobAlertDecisionLock(_blobs, _time, NullLogger<BlobAlertDecisionLock>.Instance).AcquireAsync(ct);

        // Act
        var acquiring = CreateLock().AcquireAsync(ct);

        // Assert
        await using var held = await acquiring.WaitAsync(TimeSpan.FromSeconds(10), ct);
    }
}
