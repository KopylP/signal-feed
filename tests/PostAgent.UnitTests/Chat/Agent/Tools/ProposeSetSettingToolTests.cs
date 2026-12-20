using System.Globalization;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class ProposeSetSettingToolTests
{
    private readonly ChatToolServices _services = new();

    private static string AnyDigestSize() => Any.Int(1, AgentOptions.MaxDigestItems).ToString(CultureInfo.InvariantCulture);

    [Fact]
    public async Task ProposeSet_WhenValueIsValid_AddsStepToPlanWithoutSaving()
    {
        // Arrange
        var size = AnyDigestSize();
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ProposeSet("DigestSize", size, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("Nothing is changed yet", answer);
        Assert.Equal([new SettingChange(SettingChangeKind.Set, "DigestSize", size)], turn.Plan.Changes);
        _services.VerifyNothingSaved();
    }

    [Theory]
    [InlineData("DigestSize", "9999")]      // out of range
    [InlineData("OpenAIApiKey", "sk-evil")] // not a setting the reader can change
    public async Task ProposeSet_WhenValueOrKeyIsNotAllowed_RejectsIt(string key, string value)
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ProposeSet(key, value, TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Rejected", answer);
        Assert.Empty(turn.Plan.Changes);
    }

    [Fact]
    public async Task ProposeSet_WhenSameSettingIsProposedTwice_KeepsLastValueOnly()
    {
        // Arrange
        var (turn, tools) = _services.Turn();
        var shim = new ToolShim(tools);
        await shim.ProposeSet("DigestSize", AnyDigestSize(), TestContext.Current.CancellationToken);
        var last = AnyDigestSize();

        // Act
        await shim.ProposeSet("DigestSize", last, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([new SettingChange(SettingChangeKind.Set, "DigestSize", last)], turn.Plan.Changes);
    }

    [Fact]
    public async Task ProposeSet_WhenQuietHoursAreADash_TurnsThemOff()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        await new ToolShim(tools).ProposeSet("AlertQuietHours", "-", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([new SettingChange(SettingChangeKind.Set, "AlertQuietHours", string.Empty)], turn.Plan.Changes);
    }

    [Fact]
    public async Task ProposeSet_WhenPlanIsFull_RefusesMore()
    {
        // Arrange
        var (turn, tools) = _services.Turn();
        var shim = new ToolShim(tools);
        foreach (var key in new[] { "DigestSize", "InterestingThreshold", "AlertThreshold", "BurstMinPosts", "AlertWindowHours", "AlertCooldownHours", "AlertMaxPerRun", "MinPostChars" })
        {
            Assert.StartsWith("Added", await shim.ProposeSet(key, "2", TestContext.Current.CancellationToken));
        }

        // Act
        var answer = await shim.ProposeSet("MaxItemsPerGroup", "2", TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("Too many", answer);
        Assert.Equal(SettingsProposal.MaxChanges, turn.Plan.Changes.Count);
    }
}
