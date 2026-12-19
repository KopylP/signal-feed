using Microsoft.Extensions.Options;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class AgentOptionsValidatorTests
{
    private const string KeyVaultReference = "@Microsoft.KeyVault(SecretUri=https://kv.vault.azure.net/secrets/x/)";

    private static ValidateOptionsResult Validate(Action<AgentOptions>? configure = null) =>
        new AgentOptionsValidator().Validate(null, OptionsFactory.Valid(configure));

    [Fact]
    public void Validate_WhenOnlyRequiredSettingsAreSet_Succeeds()
    {
        // Act
        var result = Validate();

        // Assert
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validate_WhenChatIdIsNotSet_Succeeds()
    {
        // Act (pairing can provide the chat)
        var result = Validate(o => o.TelegramChatId = 0);

        // Assert
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validate_WhenQuietHoursAreMalformed_ReportsThemAtStartup()
    {
        // Act
        var result = Validate(o => o.AlertQuietHours = "23-07");

        // Assert
        Assert.True(result.Failed);
        Assert.Contains("AlertQuietHours", result.FailureMessage);
    }

    [Fact]
    public void Validate_WhenAlertTimeZoneIsUnknown_ReportsIt()
    {
        // Act
        var result = Validate(o =>
        {
            o.AlertQuietHours = "23:00-07:00";
            o.AlertTimeZone = "Europe/Nowhere";
        });

        // Assert
        Assert.Contains("AlertTimeZone", result.FailureMessage);
    }

    [Fact]
    public void Validate_WhenReaderTimeZoneIsUnknown_ReportsItAlone()
    {
        // Act
        var result = Validate(o => o.TimeZone = "Europe/Nowhere");

        // Assert
        Assert.Contains("TimeZone", result.FailureMessage);
        Assert.DoesNotContain("AlertTimeZone", result.FailureMessage);
    }

    [Fact]
    public void Validate_WhenAlertLookbackIsLongerThanRetainedData_ReportsRetention()
    {
        // Act
        var result = Validate(o =>
        {
            o.AlertWindowHours = 20;
            o.AlertCooldownHours = 6;
            o.RetentionDays = 1;
        });

        // Assert
        Assert.Contains("RetentionDays", result.FailureMessage);
    }

    [Fact]
    public void Validate_WhenSourceListHasNoName_ReportsSources()
    {
        // Act
        var result = Validate(o => o.Sources = " , ");

        // Assert
        Assert.Contains("Sources", result.FailureMessage);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("has space in it 0123456789")]
    [InlineData("слово-слово-слово-слово")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789")]
    public void Validate_WhenPairingKeyIsShortLongOrNotDeepLinkSafe_ReportsIt(string key)
    {
        // Act
        var result = Validate(o => o.TelegramPairingKey = key);

        // Assert
        Assert.Contains("TelegramPairingKey", result.FailureMessage);
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("слово")]
    [InlineData("semi;colon")]
    public void Validate_WhenWebhookSecretIsOutsideTelegramAlphabet_ReportsIt(string secret)
    {
        // Act
        var result = Validate(o => o.TelegramWebhookSecret = secret);

        // Assert
        Assert.Contains("TelegramWebhookSecret", result.FailureMessage);
    }

    [Theory]
    [InlineData(nameof(AgentOptions.TelegramPairingKey))]
    [InlineData(nameof(AgentOptions.TelegramWebhookSecret))]
    public void Validate_WhenPairingSecretIsUnresolvedKeyVaultReference_ReportsIt(string setting)
    {
        // Act
        var result = Validate(o => typeof(AgentOptions).GetProperty(setting)!.SetValue(o, KeyVaultReference));

        // Assert
        Assert.Contains(setting, result.FailureMessage);
    }

    [Fact]
    public void Validate_WhenSecretIsUnresolvedKeyVaultReference_ReportsItBySecretName()
    {
        // Act
        var result = Validate(o => o.OpenAIApiKey = "@Microsoft.KeyVault(SecretUri=https://kv.vault.azure.net/secrets/OpenAIApiKey/)");

        // Assert
        Assert.Contains("OpenAIApiKey", result.FailureMessage);
        Assert.Contains("Key Vault", result.FailureMessage);
    }
}
