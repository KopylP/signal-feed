using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Shared.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobLockTests(AzuriteFixture azurite) : IAsyncLifetime
{
    // The retry delay of a waiting caller.
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    private readonly FakeTimeProvider _time = new(TestClock.Now);
    private BlobClient _blob = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        var container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.SettingsContainer, cancellationToken: Ct)).Value;
        _blob = container.GetBlobClient("locks/test.lock");
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task<IAsyncDisposable?> TryAcquireAsync() => BlobLock.TryAcquireAsync(_blob, _time, NullLogger.Instance, Ct);

    // Moves the clock on until the waiting caller is done; each step lets one retry run.
    private async Task<T> AdvanceUntilDoneAsync<T>(Task<T> waiting)
    {
        for (var step = 0; step < 100 && !waiting.IsCompleted; step++)
        {
            _time.Advance(RetryDelay);
            await Task.Delay(50, Ct);
        }

        return await waiting;
    }

    [Fact]
    public async Task TryAcquireAsync_WhenLockBlobDoesNotExist_CreatesAndLeasesIt()
    {
        // Act
        await using var held = await TryAcquireAsync();

        // Assert
        Assert.NotNull(held);
        Assert.Equal(LeaseState.Leased, (await _blob.GetPropertiesAsync(cancellationToken: Ct)).Value.LeaseState);
    }

    [Fact]
    public async Task TryAcquireAsync_WhenLockIsHeld_ReturnsNull()
    {
        // Arrange
        await using var held = await TryAcquireAsync();

        // Act
        var second = await TryAcquireAsync();

        // Assert
        Assert.Null(second);
    }

    [Fact]
    public async Task TryAcquireAsync_WhenHolderReleasedIt_AcquiresIt()
    {
        // Arrange
        await (await TryAcquireAsync())!.DisposeAsync();

        // Act
        await using var held = await TryAcquireAsync();

        // Assert
        Assert.NotNull(held);
    }

    [Fact]
    public async Task AcquireAsync_WhenLockIsHeld_WaitsUntilItIsReleased()
    {
        // Arrange
        var holder = (await TryAcquireAsync())!;
        var waiting = BlobLock.AcquireAsync(_blob, _time, NullLogger.Instance, Ct);
        await Task.Delay(300, Ct);
        Assert.False(waiting.IsCompleted);

        // Act
        await holder.DisposeAsync();

        // Assert
        await using var held = await AdvanceUntilDoneAsync(waiting);
        Assert.Equal(LeaseState.Leased, (await _blob.GetPropertiesAsync(cancellationToken: Ct)).Value.LeaseState);
    }

    [Fact]
    public async Task AcquireAsync_WhenLockStaysBusyForTwoMinutes_ThrowsTimeout()
    {
        // The caller fails and its queue retries later.
        // Arrange
        await using var holder = await TryAcquireAsync();

        // Act
        var waiting = BlobLock.AcquireAsync(_blob, _time, NullLogger.Instance, Ct);

        // Assert
        await Assert.ThrowsAsync<TimeoutException>(() => AdvanceUntilDoneAsync(waiting));
    }
}
