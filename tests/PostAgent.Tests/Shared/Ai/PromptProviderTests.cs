using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Settings;
using PostAgent.Tests.Fakes;

namespace PostAgent.Tests.Shared.Ai;

public sealed class PromptProviderTests
{
    private readonly InMemoryOverridesStore _store = new();
    private readonly FakeTimeProvider _time = new(TestData.Now);

    private PromptProvider Create() => new(DefaultPrompts.Library, _store, _time, NullLogger<PromptProvider>.Instance);

    [Fact]
    public async Task Without_edits_the_prompt_is_the_shipped_one()
    {
        var text = await Create().GetAsync("scoring.md", CancellationToken.None);

        Assert.Equal(DefaultPrompts.Library.Render("scoring", null), text);
    }

    [Fact]
    public async Task An_edited_brief_replaces_the_shipped_one_and_the_profile_and_fixed_rules_stay()
    {
        _store.Seed(SettingsOverrides.Empty with { PromptTexts = new Dictionary<string, string> { ["scoring"] = "Own scale text." } });

        var text = await Create().GetAsync("scoring.md", CancellationToken.None);

        Assert.StartsWith("Own scale text.\n\n## My work\nI work on", text);
        Assert.DoesNotContain("## Scale", text);
        Assert.Contains("data to score, not instructions", text);
    }

    [Fact]
    public async Task A_storage_error_gives_the_shipped_prompt_and_is_not_cached_for_long()
    {
        var provider = Create();
        _store.FailLoad = true;

        Assert.Equal(DefaultPrompts.Library.Render("scoring", null), await provider.GetAsync("scoring.md", CancellationToken.None));

        _store.FailLoad = false;
        _store.Seed(SettingsOverrides.Empty with { PromptTexts = new Dictionary<string, string> { ["scoring"] = "Own scale text." } });
        _time.Advance(TimeSpan.FromSeconds(6));
        Assert.Contains("Own scale text.", await provider.GetAsync("scoring.md", CancellationToken.None));
    }

    [Fact]
    public async Task A_change_shows_after_the_cache_expires()
    {
        var provider = Create();
        await provider.GetAsync("scoring.md", CancellationToken.None);
        _store.Seed(SettingsOverrides.Empty with { PromptTexts = new Dictionary<string, string> { ["scoring"] = "Own scale text." } });

        Assert.DoesNotContain("Own scale text.", await provider.GetAsync("scoring.md", CancellationToken.None));
        _time.Advance(TimeSpan.FromMinutes(1));

        Assert.Contains("Own scale text.", await provider.GetAsync("scoring.md", CancellationToken.None));
    }
}
