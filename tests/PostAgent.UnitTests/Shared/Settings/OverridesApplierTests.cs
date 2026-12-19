using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class OverridesApplierTests
{
    [Fact]
    public void Apply_WhenOverridesFollowTopics_ReplacesAppTopics()
    {
        // Act
        var applied = OverridesApplier.Apply(OptionsFactory.Default(o => o.Watches = "old topic"), SettingsOverrides.Empty with { Watches = ["a b", "c"] });

        // Assert
        Assert.Equal(["a b", "c"], applied.WatchList);
    }
}
