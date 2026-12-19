using PostAgent.Shared.Settings;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SettingsCatalogTests
{
    private static readonly string[] NotEditable =
    [
        "OpenAIApiKey", "TelegramBotToken", "TelegramApiHash", "TelegramPairingKey", "TelegramWebhookSecret", "TelegramChatId",
        "TelegramApiId", "SessionBlobContainer", "ManualRunsEnabled", "RetentionDays", "FirstRunLookbackHours",
    ];

    public static TheoryData<string> Keys() => [.. SettingsCatalog.All.Select(d => d.Key)];

    [Fact]
    public void Find_WhenSettingIsNumber_ReadsBoundsFromRangeAttribute()
    {
        // Act
        var digestSize = SettingsCatalog.Find("DigestSize");
        var threshold = SettingsCatalog.Find("AlertThreshold");

        // Assert
        Assert.Equal((1, AgentOptions.MaxDigestItems), (digestSize?.Min, digestSize?.Max));
        Assert.Equal((0, 10), (threshold?.Min, threshold?.Max));
    }

    [Theory]
    [InlineData("OpenAIModel")]
    [InlineData("OpenAIChatModel")]
    public void Find_WhenSettingIsModel_IsChoiceOfThreeListedModels(string key)
    {
        // Act
        var definition = SettingsCatalog.Find(key);

        // Assert
        Assert.Equal(SettingKind.Choice, definition?.Kind);
        Assert.Equal(["gpt-5.4-nano", "gpt-6.1-terra", "gpt-6.1-sol"], definition?.Choices.Select(c => c.Value));
    }

    [Fact]
    public void Find_WhenSettingIsReasoningEffort_IsChoiceOfFourLevels()
    {
        // Act
        var definition = SettingsCatalog.Find("ChatReasoningEffort");

        // Assert
        Assert.Equal(["none", "low", "medium", "high"], definition?.Choices.Select(c => c.Value));
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void All_EveryKey_IsPropertyOfAgentOptions(string key)
    {
        // Act
        var property = typeof(AgentOptions).GetProperty(key);

        // Assert
        Assert.NotNull(property);
    }

    [Fact]
    public void All_HasNoSecretOrInfrastructureKey()
    {
        // Act
        var keys = SettingsCatalog.All.Select(d => d.Key);

        // Assert
        Assert.Empty(keys.Intersect(NotEditable));
    }

    [Fact]
    public void InGroup_EveryGroupExceptSources_HasSettings()
    {
        // Act
        var groups = Enum.GetValues<SettingGroup>().Where(g => g != SettingGroup.Sources).ToDictionary(g => g, SettingsCatalog.InGroup);

        // Assert
        Assert.All(groups, g => Assert.NotEmpty(g.Value));
    }
}
