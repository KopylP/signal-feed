using System.Diagnostics;
using PostAgent.Shared.Notifications;

namespace PostAgent.UnitTests.Shared.Notifications;

public sealed class TelegramTokenRedactorTests
{
    private const string Token = "123456:ABC-DEF_secret";

    [Fact]
    public void OnEnd_ForBotApiCall_RemovesBotTokenFromUrlAndName()
    {
        // Arrange
        using var activity = HttpActivity($"POST /bot{Token}/sendMessage", $"https://api.telegram.org/bot{Token}/sendMessage");

        // Act
        new TelegramTokenRedactor().OnEnd(activity);

        // Assert
        Assert.Equivalent(
            new { Name = "POST /bot***/sendMessage", Url = "https://api.telegram.org/bot***/sendMessage" },
            new { Name = activity.DisplayName, Url = activity.GetTagItem("url.full") });
    }

    [Fact]
    public void OnEnd_ForFileLink_RemovesBotToken()
    {
        // Arrange
        using var activity = HttpActivity("GET", $"https://api.telegram.org/file/bot{Token}/photos/file_1.jpg");

        // Act
        new TelegramTokenRedactor().OnEnd(activity);

        // Assert
        Assert.Equal("https://api.telegram.org/file/bot***/photos/file_1.jpg", activity.GetTagItem("url.full"));
    }

    [Fact]
    public void OnEnd_ForOtherCall_LeavesItUntouched()
    {
        // Arrange
        using var activity = HttpActivity("POST", "https://api.openai.com/v1/responses");
        activity.SetTag("http.response.status_code", 200);

        // Act
        new TelegramTokenRedactor().OnEnd(activity);

        // Assert
        Assert.Equivalent(
            new { Name = "POST", Url = "https://api.openai.com/v1/responses", Status = 200 },
            new { Name = activity.DisplayName, Url = activity.GetTagItem("url.full"), Status = activity.GetTagItem("http.response.status_code") });
    }

    private static Activity HttpActivity(string name, string url)
    {
        var activity = new Activity("System.Net.Http.HttpRequestOut") { DisplayName = name };
        activity.SetTag("url.full", url);
        return activity;
    }
}
