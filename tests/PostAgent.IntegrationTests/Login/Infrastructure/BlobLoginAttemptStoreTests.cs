using System.Text;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Options;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Login;
using PostAgent.Login.Infrastructure;
using PostAgent.Shared.Infrastructure;
using PostAgent.TestKit;
using PostAgent.TestKit.Login;
using PostAgent.TestKit.TelegramSession;

namespace PostAgent.IntegrationTests.Login.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class BlobLoginAttemptStoreTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = TestClock.Now;
    private static readonly LoginSubmission CodeForm = new(null, "12345", null);

    private BlobContainerClient _container = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        _container = (await azurite.CreateBlobServiceClient().CreateBlobContainerAsync(StorageNames.DefaultSessionContainer, cancellationToken: Ct)).Value;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private BlobClient AttemptBlob => _container.GetBlobClient(StorageNames.LoginAttemptBlob);

    private BlobLoginAttemptStore Store() => new(azurite.CreateBlobServiceClient(), new PrefixCipher(), Options.Create(OptionsFactory.Valid()));

    private async Task<BlobLoginAttemptStore> RunningAsync(LoginAttempt? attempt = null)
    {
        var store = Store();
        Assert.True(await store.TryStartAsync(attempt ?? LoginAttemptFactory.Running(), Now, Ct));
        return store;
    }

    [Fact]
    public async Task GetAsync_WhenNoSignInIsRunning_ReturnsNull()
    {
        // Act
        var attempt = await Store().GetAsync(Ct);

        // Assert
        Assert.Null(attempt);
    }

    [Fact]
    public async Task TryStartAsync_WhenNoSignInIsRunning_StoresAttemptSealed()
    {
        // Storage access alone must not reveal a phone or a code in transit (ADR-0017).
        // Arrange
        var store = Store();

        // Act
        var started = await store.TryStartAsync(LoginAttemptFactory.Running(), Now, Ct);

        // Assert
        Assert.True(started);
        Assert.Equal(LoginAttemptFactory.Running(), await store.GetAsync(Ct));
        var stored = (await AttemptBlob.DownloadContentAsync(Ct)).Value.Content.ToArray();
        Assert.StartsWith($"sealed:{StorageNames.LoginAttemptBlob}:", Encoding.UTF8.GetString(stored), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TryStartAsync_WhenAnotherAttemptIsRunning_ReturnsFalseAndKeepsIt()
    {
        // Arrange
        var store = await RunningAsync();

        // Act
        var started = await store.TryStartAsync(LoginAttemptFactory.Running(id: "attempt-2"), Now, Ct);

        // Assert
        Assert.False(started);
        Assert.Equal(LoginAttemptFactory.Id, (await store.GetAsync(Ct))?.Id);
    }

    [Fact]
    public async Task TryStartAsync_WhenPreviousAttemptExpired_ReplacesIt()
    {
        // Arrange
        var store = await RunningAsync();

        // Act
        var started = await store.TryStartAsync(LoginAttemptFactory.Running(id: "attempt-2"), Now + LoginInbox.AttemptLifetime, Ct);

        // Assert
        Assert.True(started);
        Assert.Equal("attempt-2", (await store.GetAsync(Ct))?.Id);
    }

    [Fact]
    public async Task TryStartAsync_WhenBlobIsUnreadable_ReplacesIt()
    {
        // A blob in clear or under another key must not block /login.
        // Arrange
        await AttemptBlob.UploadAsync(BinaryData.FromString("""{"Id":"in clear"}"""), Ct);
        var store = Store();

        // Act
        var started = await store.TryStartAsync(LoginAttemptFactory.Running(), Now, Ct);

        // Assert
        Assert.True(started);
        Assert.Equal(LoginAttemptFactory.Id, (await store.GetAsync(Ct))?.Id);
    }

    [Fact]
    public async Task TrySubmitAsync_WhenAttemptIsRunning_StoresFormAndCountsIt()
    {
        // Arrange
        var store = await RunningAsync();

        // Act
        var submitted = await store.TrySubmitAsync(LoginAttemptFactory.Id, CodeForm, Now, Ct);

        // Assert
        Assert.True(submitted);
        var attempt = await store.GetAsync(Ct);
        Assert.Equivalent(new { Code = "12345", Submissions = 1 }, attempt);
    }

    [Fact]
    public async Task TrySubmitAsync_WhenSubmissionsAreUsedUp_ReturnsFalse()
    {
        // A form can be sent a few times, but not used to guess codes.
        // Arrange
        var store = await RunningAsync(LoginAttemptFactory.Running() with { Submissions = LoginAttempt.MaxSubmissions });

        // Act
        var submitted = await store.TrySubmitAsync(LoginAttemptFactory.Id, CodeForm, Now, Ct);

        // Assert
        Assert.False(submitted);
        Assert.Null((await store.GetAsync(Ct))?.Code);
    }

    [Fact]
    public async Task TrySubmitAsync_WhenAttemptIdDiffers_ReturnsFalse()
    {
        // Arrange
        var store = await RunningAsync();

        // Act
        var submitted = await store.TrySubmitAsync("attempt-guess", CodeForm, Now, Ct);

        // Assert
        Assert.False(submitted);
    }

    [Fact]
    public async Task TrySubmitAsync_WhenAttemptExpired_ReturnsFalse()
    {
        // Arrange
        var store = await RunningAsync();

        // Act
        var submitted = await store.TrySubmitAsync(LoginAttemptFactory.Id, CodeForm, Now + LoginInbox.AttemptLifetime, Ct);

        // Assert
        Assert.False(submitted);
    }

    [Fact]
    public async Task TakeSubmissionAsync_WhenFormWaits_ReturnsItAndClearsItFromStorage()
    {
        // What the owner typed stays in storage only until it is used.
        // Arrange
        var store = await RunningAsync();
        await store.TrySubmitAsync(LoginAttemptFactory.Id, CodeForm, Now, Ct);

        // Act
        var taken = await store.TakeSubmissionAsync(LoginAttemptFactory.Id, Ct);

        // Assert
        Assert.Equal(CodeForm, taken);
        Assert.Equivalent(new { Phone = (string?)null, Code = (string?)null, Proof = (PasswordProof?)null, Submissions = 1 }, await store.GetAsync(Ct));
    }

    [Fact]
    public async Task TakeSubmissionAsync_WhenNothingWaits_ReturnsNull()
    {
        // Arrange
        var store = await RunningAsync();

        // Act
        var taken = await store.TakeSubmissionAsync(LoginAttemptFactory.Id, Ct);

        // Assert
        Assert.Null(taken);
    }

    [Fact]
    public async Task SetChallengeAsync_WhenProofWaits_PublishesChallengeAndDropsStaleProof()
    {
        // A proof is good for one challenge only.
        // Arrange
        var store = await RunningAsync();
        await store.TrySubmitAsync(LoginAttemptFactory.Id, new LoginSubmission(null, null, LoginAttemptFactory.Proof()), Now, Ct);

        // Act
        await store.SetChallengeAsync(LoginAttemptFactory.Id, LoginAttemptFactory.Challenge(srpId: 9), Ct);

        // Assert
        var attempt = await store.GetAsync(Ct);
        Assert.Equal(9, attempt?.Challenge?.SrpId);
        Assert.Null(attempt?.Proof);
    }

    [Fact]
    public async Task DeleteAsync_WhenIdMatches_RemovesAttempt()
    {
        // Arrange
        var store = await RunningAsync();

        // Act
        await store.DeleteAsync(LoginAttemptFactory.Id, Ct);

        // Assert
        Assert.False(await AttemptBlob.ExistsAsync(Ct));
    }

    [Fact]
    public async Task DeleteAsync_WhenNewerAttemptIsRunning_KeepsIt()
    {
        // Arrange
        var store = await RunningAsync(LoginAttemptFactory.Running(id: "attempt-2"));

        // Act
        await store.DeleteAsync(LoginAttemptFactory.Id, Ct);

        // Assert
        Assert.Equal("attempt-2", (await store.GetAsync(Ct))?.Id);
    }
}
