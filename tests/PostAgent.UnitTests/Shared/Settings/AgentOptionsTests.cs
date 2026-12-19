using System.ComponentModel.DataAnnotations;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class AgentOptionsTests
{
    private static List<ValidationResult> Validate(AgentOptions options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void SourceList_WhenTypedInDifferentForms_IsTrimmedNormalizedAndDeduplicated()
    {
        // Arrange
        var options = OptionsFactory.Default(o => o.Sources = " @News, https://t.me/chat/ ,news,, T.me/Other ");

        // Act
        var sources = options.SourceList;

        // Assert
        Assert.Equal(["news", "chat", "other"], sources);
    }

    [Fact]
    public void AlertSourceSet_WhenSettingIsEmpty_IsEmpty()
    {
        // Act
        var sources = OptionsFactory.Default().AlertSourceSet;

        // Assert
        Assert.Empty(sources);
    }

    [Theory]
    [InlineData(nameof(AgentOptions.OpenAIApiKey))]
    [InlineData(nameof(AgentOptions.TelegramBotToken))]
    [InlineData(nameof(AgentOptions.TelegramApiHash))]
    [InlineData(nameof(AgentOptions.TelegramPairingKey))]
    [InlineData(nameof(AgentOptions.TelegramWebhookSecret))]
    public void Validate_WhenRequiredSettingIsMissing_ReportsItByName(string setting)
    {
        // Arrange
        var options = OptionsFactory.Valid();
        typeof(AgentOptions).GetProperty(setting)!.SetValue(options, string.Empty);

        // Act
        var results = Validate(options);

        // Assert
        Assert.Contains(setting, Assert.Single(results).MemberNames);
    }

    [Fact]
    public void Validate_WhenDigestSizeIsAboveMaximum_RejectsIt()
    {
        // Arrange
        var options = OptionsFactory.Valid(o => o.DigestSize = AgentOptions.MaxDigestItems + 1);

        // Act
        var results = Validate(options);

        // Assert
        Assert.Contains(nameof(AgentOptions.DigestSize), results.SelectMany(r => r.MemberNames));
    }
}
