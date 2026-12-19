using Microsoft.ApplicationInsights.DataContracts;
using PostAgent.Shared.Notifications;

namespace PostAgent.UnitTests.Shared.Notifications;

public sealed class TelegramTokenRedactorTests
{
    private const string Token = "123456:ABC-DEF_secret";

    [Fact]
    public void Initialize_ForTelegramDependency_RemovesBotToken()
    {
        // Arrange
        var dependency = new DependencyTelemetry
        {
            Type = "Http",
            Target = "api.telegram.org",
            Name = $"POST /bot{Token}/sendMessage",
            Data = $"https://api.telegram.org/bot{Token}/sendMessage",
        };

        // Act
        new TelegramTokenRedactor().Initialize(dependency);

        // Assert
        Assert.Equal("POST /bot***/sendMessage", dependency.Name);
        Assert.Equal("https://api.telegram.org/bot***/sendMessage", dependency.Data);
    }

    [Fact]
    public void Initialize_ForOtherDependency_LeavesItUntouched()
    {
        // Arrange
        var dependency = new DependencyTelemetry { Target = "api.openai.com", Name = "POST /v1/responses", Data = "https://api.openai.com/v1/responses" };

        // Act
        new TelegramTokenRedactor().Initialize(dependency);

        // Assert
        Assert.Equal(("POST /v1/responses", "https://api.openai.com/v1/responses"), (dependency.Name, dependency.Data));
    }

    [Fact]
    public void Initialize_WhenNameAndDataAreMissing_DoesNotThrow()
    {
        // Arrange
        var dependency = new DependencyTelemetry { Target = "api.telegram.org" };

        // Act
        var redact = () => new TelegramTokenRedactor().Initialize(dependency);

        // Assert
        Assert.Null(Record.Exception(redact));
    }

    [Fact]
    public void Redact_WhenTextIsNull_ReturnsNull()
    {
        // Act
        var redacted = TelegramTokenRedactor.Redact(null);

        // Assert
        Assert.Null(redacted);
    }
}
