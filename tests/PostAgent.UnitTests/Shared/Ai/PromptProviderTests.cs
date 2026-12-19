using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Ai;

public sealed class PromptProviderTests
{
    private const string OwnBrief = "Own scale text.";

    private static readonly SettingsOverrides EditedScoring =
        SettingsOverrides.Empty with { PromptTexts = new Dictionary<string, string> { ["scoring"] = OwnBrief } };

    private readonly Mock<IOverridesStore> _store = new();
    private readonly FakeTimeProvider _time = new(TestClock.Now);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PromptProvider Provider() => new(PromptsFactory.Library, _store.Object, _time, NullLogger<PromptProvider>.Instance);

    [Fact]
    public async Task GetAsync_WhenNothingIsEdited_ReturnsShippedPrompt()
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        var text = await Provider().GetAsync("scoring.md", Ct);

        // Assert
        Assert.Equal(PromptsFactory.Library.Render("scoring", null), text);
    }

    [Fact]
    public async Task GetAsync_WhenBriefIsEdited_ReplacesBriefAndKeepsProfileAndFixedRules()
    {
        // Arrange
        _store.SetupStored(EditedScoring);

        // Act
        var text = await Provider().GetAsync("scoring.md", Ct);

        // Assert
        Assert.Equal(PromptsFactory.Library.Render("scoring", EditedScoring.PromptTexts), text);
        Assert.StartsWith(OwnBrief + "\n\n## My work\n", text);
        Assert.EndsWith(PromptsFactory.Library.Contract("scoring"), text);
    }

    [Fact]
    public async Task GetAsync_WithinTenSeconds_ReadsStoreOnce()
    {
        // Arrange
        _store.SetupStored(null);
        var provider = Provider();
        await provider.GetAsync("scoring.md", Ct);
        _store.SetupStored(EditedScoring);
        _time.Advance(TimeSpan.FromSeconds(9));

        // Act
        var text = await provider.GetAsync("digest.md", Ct);

        // Assert
        Assert.Equal(PromptsFactory.Library.Render("digest", null), text);
        _store.Verify(s => s.LoadAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAsync_WhenCacheExpires_ReturnsNewEdit()
    {
        // Arrange
        _store.SetupStored(null);
        var provider = Provider();
        await provider.GetAsync("scoring.md", Ct);
        _store.SetupStored(EditedScoring);
        _time.Advance(TimeSpan.FromSeconds(10));

        // Act
        var text = await provider.GetAsync("scoring.md", Ct);

        // Assert
        Assert.StartsWith(OwnBrief, text);
    }

    [Fact]
    public async Task GetAsync_WhenStoreFails_ReturnsShippedPromptAndReadsAgainAfterFiveSeconds()
    {
        // Arrange
        _store.SetupLoadFailure(new InvalidOperationException("storage down"));
        var provider = Provider();
        var whileFailing = await provider.GetAsync("scoring.md", Ct);
        _store.SetupStored(EditedScoring);
        _time.Advance(TimeSpan.FromSeconds(5));

        // Act
        var afterwards = await provider.GetAsync("scoring.md", Ct);

        // Assert
        Assert.Equal(PromptsFactory.Library.Render("scoring", null), whileFailing);
        Assert.StartsWith(OwnBrief, afterwards);
    }
}
