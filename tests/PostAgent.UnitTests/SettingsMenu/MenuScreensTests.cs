using PostAgent.SettingsMenu;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.SettingsMenu;

public sealed class MenuScreensTests
{
    private static SettingsOverrides Set(string key, string value) =>
        SettingsOverrides.Empty with { Values = new Dictionary<string, string> { [key] = value } };

    [Fact]
    public void Group_WhenValueIsSetFromBot_MarksItAndOffersReset()
    {
        // Act
        var screen = MenuScreens.Group(SettingGroup.Digest, new AgentOptions { DigestSize = 9 }, Set("DigestSize", "9"));

        // Assert
        Assert.Equal(1, screen.Html.Count(c => c == '✎'));
        Assert.Contains("r:DigestSize", screen.Keyboard.ButtonData());
    }

    [Fact]
    public void Group_WhenValuesComeFromAppSettings_MarksNothingAndOffersNoReset()
    {
        // Act
        var screen = MenuScreens.Group(SettingGroup.Digest, new AgentOptions(), SettingsOverrides.Empty);

        // Assert
        Assert.DoesNotContain('✎', screen.Html);
        Assert.DoesNotContain(screen.Keyboard.ButtonData(), data => data.StartsWith("r", StringComparison.Ordinal));
    }

    [Fact]
    public void Group_WhenSeveralValuesAreSetFromBot_OffersResetOfWholeGroup()
    {
        // Arrange
        var overrides = SettingsOverrides.Empty with { Values = new Dictionary<string, string> { ["DigestSize"] = "9", ["InterestingThreshold"] = "6" } };

        // Act
        var screen = MenuScreens.Group(SettingGroup.Digest, new AgentOptions(), overrides);

        // Assert
        Assert.Contains("rg:Digest", screen.Keyboard.ButtonData());
    }

    [Fact]
    public void Group_WhenNumberIsAtMaximum_PlusStaysAtMaximum()
    {
        // Act
        var screen = MenuScreens.Group(SettingGroup.Digest, new AgentOptions { DigestSize = AgentOptions.MaxDigestItems }, SettingsOverrides.Empty);

        // Assert
        var buttons = screen.Keyboard.ButtonData();
        Assert.Contains($"n:DigestSize:{AgentOptions.MaxDigestItems}", buttons);
        Assert.Contains($"n:DigestSize:{AgentOptions.MaxDigestItems - 1}", buttons);
    }

    [Fact]
    public void Group_WhenTextValueHoldsHtml_EscapesIt()
    {
        // Act
        var screen = MenuScreens.Group(SettingGroup.Alerts, new AgentOptions { AlertTimeZone = "<b>x" }, SettingsOverrides.Empty);

        // Assert
        Assert.DoesNotContain("<b>x", screen.Html);
        Assert.Contains("&lt;b&gt;x", screen.Html);
    }

    [Fact]
    public void Group_Always_LeadsBackToMainScreen()
    {
        // Act
        var screen = MenuScreens.Group(SettingGroup.Chat, new AgentOptions(), SettingsOverrides.Empty);

        // Assert
        Assert.Equal("m", screen.Keyboard.ButtonData()[^1]);
    }

    [Fact]
    public void Choice_WhenCurrentModelIsOnList_MarksItAndLeadsBackToGroup()
    {
        // Act
        var screen = MenuScreens.Choice(SettingsCatalog.Find("OpenAIChatModel")!, new AgentOptions { OpenAIChatModel = "gpt-6.1-terra" });

        // Assert
        var marked = screen.Keyboard.Rows.SelectMany(r => r).Where(b => b.Text.Contains('✅'));
        Assert.Equal("c:OpenAIChatModel:1", Assert.Single(marked).Data);
        Assert.Equal("g:Chat", screen.Keyboard.ButtonData()[^1]);
    }

    [Fact]
    public void Choice_WhenCurrentModelIsNotOnList_ShowsItAndMarksNone()
    {
        // Act
        var screen = MenuScreens.Choice(SettingsCatalog.Find("OpenAIModel")!, new AgentOptions { OpenAIModel = "gpt-custom" });

        // Assert
        Assert.Contains("gpt-custom", screen.Html);
        Assert.Contains(SettingsMenuTexts.NotOnTheList, screen.Html);
        Assert.DoesNotContain(screen.Keyboard.Rows.SelectMany(r => r), b => b.Text.Contains('✅'));
    }

    [Fact]
    public void Ask_WhenErrorIsGiven_ShowsItEscapedUnderQuestion()
    {
        // Act
        var screen = MenuScreens.Ask(SettingsCatalog.Find("AlertQuietHours")!, "bad <value>");

        // Assert
        Assert.Contains(SettingsMenuTexts.AskQuietHours, screen.Html);
        Assert.Contains("⚠️ bad &lt;value&gt;", screen.Html);
        Assert.Equal(["x"], screen.Keyboard.ButtonData());
    }

    [Theory]
    [InlineData(false, false, null)]
    [InlineData(true, false, SettingsMenuTexts.OverridesIgnored)]
    [InlineData(true, true, SettingsMenuTexts.OverridesUnreadable)]
    public void Home_WhenBotValuesAreIgnored_SaysWhyAndOffersResetAll(bool ignored, bool unreadable, string? warning)
    {
        // Act
        var screen = MenuScreens.Home(ignored, unreadable);

        // Assert
        Assert.Equal(warning is null ? SettingsMenuTexts.MainTitle : SettingsMenuTexts.MainTitle + "\n\n" + warning, screen.Html);
        Assert.Equal(warning is not null, screen.Keyboard.ButtonData().Contains("ra"));
    }

    [Fact]
    public void Sources_WhenListIsSetFromBot_SaysAppSettingIsIgnoredAndOffersReset()
    {
        // Act
        var screen = MenuScreens.Sources([new SourceEntry("news_one", true)], [], fromBot: true);

        // Assert
        Assert.Contains(SettingsMenuTexts.SourcesFromBot, screen.Html);
        Assert.Contains("rg:Sources", screen.Keyboard.ButtonData());
    }

    [Fact]
    public void Sources_WhenListComesFromAppSettings_OffersNoReset()
    {
        // Act
        var screen = MenuScreens.Sources([new SourceEntry("news_one", true)], [], fromBot: false);

        // Assert
        Assert.DoesNotContain(SettingsMenuTexts.SourcesFromBot, screen.Html);
        Assert.DoesNotContain("rg:Sources", screen.Keyboard.ButtonData());
    }

    [Fact]
    public void Sources_ForEachSource_ShowsItsStateAndOffersAlertAndRemove()
    {
        // Act
        var screen = MenuScreens.Sources([new SourceEntry("news_one", true), new SourceEntry("fresh_one", false)], ["fresh_one"]);

        // Assert
        Assert.Contains("✅ @news_one\n⏳ @fresh_one 🚨", screen.Html);
        Assert.Equal(["sl:news_one", "sd:news_one", "sl:fresh_one", "sd:fresh_one", "sa", "m"], screen.Keyboard.ButtonData());
    }
}
