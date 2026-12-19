using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Alerts.Infrastructure;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Alerts.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobAlertDecisionLockTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly BlobServiceClient _blobs = azurite.CreateBlobServiceClient();
    private readonly FakeTimeProvider _time = new(TestClock.Now);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(TestContext.Current.CancellationToken);
        await _blobs.CreateBlobContainerAsync(StorageNames.SettingsContainer, cancellationToken: TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private BlobAlertDecisionLock CreateLock() => new(_blobs, _time, NullLogger<BlobAlertDecisionLock>.Instance);

    private async Task<LeaseState> LeaseStateAsync(CancellationToken ct)
    {
        var blob = _blobs.GetBlobContainerClient(StorageNames.SettingsContainer).GetBlobClient(StorageNames.AlertDecisionLockBlob);
        return (await blob.GetPropertiesAsync(cancellationToken: ct)).Value.LeaseState;
    }

    [Fact]
    public async Task AcquireAsync_WhenLockIsFree_LeasesLockBlob()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        await using var held = await CreateLock().AcquireAsync(ct);

        // Assert
        Assert.Equal(LeaseState.Leased, await LeaseStateAsync(ct));
    }

    [Fact]
    public async Task DisposeAsync_WhenLockIsHeld_ReleasesLease()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var held = await CreateLock().AcquireAsync(ct);

        // Act
        await held.DisposeAsync();

        // Assert
        Assert.Equal(LeaseState.Available, await LeaseStateAsync(ct));
    }

    [Fact]
    public async Task AcquireAsync_WhenAnotherDecisionHoldsLock_WaitsUntilItIsReleased()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var first = await CreateLock().AcquireAsync(ct);
        var second = CreateLock().AcquireAsync(ct);
        await Task.Delay(TimeSpan.FromMilliseconds(500), ct);
        Assert.False(second.IsCompleted);
        await first.DisposeAsync();

        // Act: the waiting decision tries again after its retry delay
        _time.Advance(TimeSpan.FromSeconds(2));
        await using var held = await second.WaitAsync(TimeSpan.FromSeconds(10), ct);

        // Assert
        Assert.Equal(LeaseState.Leased, await LeaseStateAsync(ct));
    }
}
