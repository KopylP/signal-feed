using PostAgent.SettingsMenu;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.SettingsMenu;

public sealed class CallbackDataTests
{
    public static TheoryData<MenuAction> Actions() =>
    [
        MenuAction.Main,
        MenuAction.OpenGroup(SettingGroup.Alerts),
        MenuAction.OpenSources,
        MenuAction.OpenChoice("OpenAIModel"),
        MenuAction.SetInt("DigestSize", 8),
        MenuAction.Choose("OpenAIModel", 2),
        MenuAction.AskText("AlertQuietHours"),
        MenuAction.Reset("DigestSize"),
        MenuAction.ResetGroup(SettingGroup.Digest),
        MenuAction.Cancel,
        MenuAction.ResetAll,
        MenuAction.AddSource,
        MenuAction.RemoveSource("some_channel"),
        MenuAction.ToggleAlert("some_channel"),
        MenuAction.ApplyProposal("123456789"),
        MenuAction.DeclineProposal("123456789"),
    ];

    [Theory]
    [MemberData(nameof(Actions))]
    public void Decode_WhenDataWasEncoded_ReturnsSameAction(MenuAction action)
    {
        // Act
        var decoded = CallbackData.Decode(CallbackData.Encode(action));

        // Assert
        Assert.Equal(action, decoded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("zzz")]
    [InlineData("n:DigestSize")]
    [InlineData("n:DigestSize:abc")]
    [InlineData("g:Nope")]
    [InlineData("g:99")]
    [InlineData("c:OpenAIModel:x")]
    [InlineData("sd:")]
    [InlineData("m:extra")]
    public void Decode_WhenDataIsUnknownOrMalformed_ReturnsNull(string? data)
    {
        // Act
        var decoded = CallbackData.Decode(data);

        // Assert
        Assert.Null(decoded);
    }

    [Fact]
    public void Encode_ForEveryButtonOfEveryScreen_StaysWithin64Bytes()
    {
        // KeyboardButton throws above 64 bytes, so building every screen with the longest names is the check.
        // Arrange
        var everything = SettingsOverrides.Empty with { Values = SettingsCatalog.All.ToDictionary(d => d.Key, _ => "1") };
        var options = new AgentOptions();
        var longest = new string('a', 32);

        // Act
        var screens = Enum.GetValues<SettingGroup>().Where(g => g != SettingGroup.Sources).Select(g => MenuScreens.Group(g, options, everything))
            .Concat(SettingsCatalog.All.Select(d => MenuScreens.Ask(d, null)))
            .Concat(SettingsCatalog.All.Where(d => d.Kind == SettingKind.Choice).Select(d => MenuScreens.Choice(d, options)))
            .Append(MenuScreens.Home(overridesIgnored: true, unreadable: true))
            .Append(MenuScreens.Sources([new SourceEntry(longest, false)], [longest], fromBot: true))
            .ToList();

        // Assert
        Assert.All(screens.SelectMany(s => s.Keyboard.ButtonData()), data => Assert.InRange(System.Text.Encoding.UTF8.GetByteCount(data), 1, 64));
    }
}
