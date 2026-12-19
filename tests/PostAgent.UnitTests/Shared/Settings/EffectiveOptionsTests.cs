using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class EffectiveOptionsTests
{
    private readonly Mock<IOverridesStore> _store = new();
    private readonly FakeTimeProvider _time = new(TestClock.Now);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private EffectiveOptions Effective(AgentOptions? app = null) =>
        new(_store.Object, Options.Create(app ?? OptionsFactory.Valid()), _time, NullLogger<EffectiveOptions>.Instance);

    private static SettingsOverrides DigestSize(string size) =>
        SettingsOverrides.Empty with { Values = new Dictionary<string, string> { ["DigestSize"] = size } };

    // An instance that has already read DigestSize 9 and cached it; the blob now holds 10.
    private async Task<EffectiveOptions> CachedNineWhileBlobHoldsTenAsync()
    {
        _store.SetupStored(DigestSize("9"));
        var effective = Effective();
        await effective.GetAsync(Ct);
        _store.SetupStored(DigestSize("10"));
        return effective;
    }

    [Fact]
    public async Task GetAsync_WhenThereIsNoBlob_ReturnsAppSettings()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        var options = await Effective(OptionsFactory.Valid(o => o.DigestSize = 4)).GetAsync(Ct);

        // Assert
        Assert.Equal(4, options.DigestSize);
    }

    [Fact]
    public async Task GetAsync_WhenBlobHasOverrides_AppliesThem()
    {
        // Arrange
        _store.SetupStored(DigestSize("9"));

        // Act
        var options = await Effective().GetAsync(Ct);

        // Assert
        Assert.Equal(9, options.DigestSize);
    }

    [Fact]
    public async Task GetAsync_WhenOverridesMakeOptionsInvalid_ReturnsAppSettings()
    {
        // Arrange
        _store.SetupStored(DigestSize("99"));

        // Act
        var options = await Effective().GetAsync(Ct);

        // Assert
        Assert.Equal(7, options.DigestSize);
    }

    [Fact]
    public async Task GetAsync_WhenStoreFails_ReturnsAppSettings()
    {
        // Arrange
        _store.SetupLoadFailure(new InvalidOperationException("storage down"));

        // Act
        var options = await Effective(OptionsFactory.Valid(o => o.DigestSize = 4)).GetAsync(Ct);

        // Assert
        Assert.Equal(4, options.DigestSize);
    }

    [Fact]
    public async Task GetAsync_WithinThirtySeconds_ReturnsCachedOptions()
    {
        // Arrange
        var effective = await CachedNineWhileBlobHoldsTenAsync();
        _time.Advance(TimeSpan.FromSeconds(29));

        // Act
        var options = await effective.GetAsync(Ct);

        // Assert
        Assert.Equal(9, options.DigestSize);
        _store.Verify(s => s.LoadAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAsync_AfterThirtySeconds_ReloadsOverrides()
    {
        // Arrange
        var effective = await CachedNineWhileBlobHoldsTenAsync();
        _time.Advance(TimeSpan.FromSeconds(30));

        // Act
        var options = await effective.GetAsync(Ct);

        // Assert
        Assert.Equal(10, options.DigestSize);
    }

    [Fact]
    public async Task GetFreshAsync_WhenOptionsAreCached_ReloadsOverrides()
    {
        // Arrange
        var effective = await CachedNineWhileBlobHoldsTenAsync();

        // Act
        var options = await effective.GetFreshAsync(Ct);

        // Assert
        Assert.Equal(10, options.DigestSize);
    }

    [Fact]
    public async Task Invalidate_WhenOptionsAreCached_MakesNextGetReload()
    {
        // Arrange
        var effective = await CachedNineWhileBlobHoldsTenAsync();

        // Act
        effective.Invalidate();

        // Assert
        Assert.Equal(10, (await effective.GetAsync(Ct)).DigestSize);
    }
}
