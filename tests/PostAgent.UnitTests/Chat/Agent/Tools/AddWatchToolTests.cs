using PostAgent.Shared.Settings;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class AddWatchToolTests
{
    private readonly ChatToolServices _services = new();

    private Task<string> AddWatchAsync(string phrase) => new ToolShim(_services.Turn().Tools).AddWatch(phrase, TestContext.Current.CancellationToken);

    [Fact]
    public async Task AddWatch_WhenTopicIsNew_FollowsCleanedTopicAtOnce()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).AddWatch("  Google   core update ", TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Done", answer);
        Assert.Empty(turn.Plan.Changes);
        var saved = Assert.Single(_services.Saved());
        Assert.Equivalent(new { Watches = new[] { "Google core update" }, Proposals = (object?)null }, saved);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ;; ")]
    public async Task AddWatch_WhenTopicIsEmpty_RefusesIt(string phrase)
    {
        // Act
        var answer = await AddWatchAsync(phrase);

        // Assert
        Assert.Contains("not a usable topic", answer);
        _services.VerifyNothingSaved();
    }

    [Fact]
    public async Task AddWatch_WhenTopicIsFollowedInAnotherCase_DoesNotAddItTwice()
    {
        // Arrange
        _services.SetupStored(SettingsOverrides.Empty with { Watches = ["google core update"] });

        // Act
        await AddWatchAsync("Google Core Update");

        // Assert
        Assert.All(_services.Saved(), s => Assert.Single(s.Watches!));
    }

    [Fact]
    public async Task AddWatch_WhenLimitIsReached_RefusesMore()
    {
        // Arrange
        _services.SetupStored(SettingsOverrides.Empty with { Watches = Enumerable.Range(1, WatchPhrases.MaxCount).Select(i => "topic" + i).ToList() });

        // Act
        var answer = await AddWatchAsync("one more");

        // Assert
        Assert.StartsWith("Not done", answer);
        _services.VerifyNothingSaved();
    }
}
