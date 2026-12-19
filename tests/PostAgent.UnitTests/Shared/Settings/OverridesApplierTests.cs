using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class OverridesApplierTests
{
    private static SettingsOverrides With(params (string Key, string Value)[] values) =>
        SettingsOverrides.Empty with { Values = values.ToDictionary(v => v.Key, v => v.Value) };

    [Fact]
    public void Apply_WhenOverridesSetNumberChoiceAndSources_AppliesThem()
    {
        // Arrange
        var overrides = With(("DigestSize", "9"), ("ChatReasoningEffort", "high")) with
        {
            Sources = [new SourceEntry("one", true), new SourceEntry("two", false)],
            AlertSources = ["two"],
        };

        // Act
        var applied = OverridesApplier.Apply(OptionsFactory.Valid(), overrides);

        // Assert
        Assert.Equal(9, applied.DigestSize);
        Assert.Equal("high", applied.ChatReasoningEffort);
        Assert.Equal(["one", "two"], applied.SourceList);
        Assert.Equal(["two"], applied.AlertSourceSet);
    }

    [Fact]
    public void Apply_WhenOverridesFollowTopics_ReplacesAppTopics()
    {
        // Act
        var applied = OverridesApplier.Apply(OptionsFactory.Default(o => o.Watches = "old topic"), SettingsOverrides.Empty with { Watches = ["a b", "c"] });

        // Assert
        Assert.Equal(["a b", "c"], applied.WatchList);
    }

    [Fact]
    public void Apply_WhenKeyIsNotOverridden_KeepsAppSetting()
    {
        // Act
        var applied = OverridesApplier.Apply(OptionsFactory.Valid(o => o.DigestSize = 5), SettingsOverrides.Empty);

        // Assert
        Assert.Equal(5, applied.DigestSize);
        Assert.Equal(["news", "chat"], applied.SourceList);
    }

    [Fact]
    public void Apply_WhenCalled_LeavesAppOptionsUnchanged()
    {
        // Arrange
        var app = OptionsFactory.Valid();

        // Act
        OverridesApplier.Apply(app, With(("DigestSize", "9")));

        // Assert
        Assert.Equal(7, app.DigestSize);
    }

    [Fact]
    public void Apply_WhenKeyIsUnknownOrNumberUnparsable_SkipsIt()
    {
        // Act
        var applied = OverridesApplier.Apply(OptionsFactory.Valid(), With(("DigestSize", "many"), ("OpenAIApiKey", "stolen"), ("Nope", "1")));

        // Assert
        Assert.Equal(7, applied.DigestSize);
        Assert.Equal("sk-test", applied.OpenAIApiKey);
    }

    [Fact]
    public void Check_WhenOptionsAreValid_ReturnsNoErrors()
    {
        // Act
        var errors = OverridesApplier.Check(OptionsFactory.Valid());

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void Check_WhenNumberIsOutOfRange_NamesField()
    {
        // Act
        var errors = OverridesApplier.Check(OptionsFactory.Valid(o => o.DigestSize = 13));

        // Assert
        Assert.Contains(errors, e => e.Contains("DigestSize", StringComparison.Ordinal));
    }

    [Fact]
    public void Check_WhenWindowPlusCooldownExceedsRetention_NamesBothFields()
    {
        // Act
        var errors = OverridesApplier.Check(OptionsFactory.Valid(o =>
        {
            o.AlertWindowHours = 20;
            o.AlertCooldownHours = 10;
            o.RetentionDays = 1;
        }));

        // Assert
        Assert.Contains(errors, e => e.Contains("AlertWindowHours", StringComparison.Ordinal) && e.Contains("AlertCooldownHours", StringComparison.Ordinal));
    }

    [Fact]
    public void Check_WhenReasoningEffortIsUnknown_ReturnsError()
    {
        // Act
        var errors = OverridesApplier.Check(OptionsFactory.Valid(o => o.ChatReasoningEffort = "extreme"));

        // Assert
        Assert.NotEmpty(errors);
    }
}
