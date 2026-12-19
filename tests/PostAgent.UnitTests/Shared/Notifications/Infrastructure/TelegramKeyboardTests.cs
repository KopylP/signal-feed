using PostAgent.Shared.Notifications;
using PostAgent.Shared.Notifications.Infrastructure;
using Telegram.Bot.Types.ReplyMarkups;
using KeyboardButton = PostAgent.Shared.Notifications.KeyboardButton;

namespace PostAgent.UnitTests.Shared.Notifications.Infrastructure;

public sealed class TelegramKeyboardTests
{
    private static InlineKeyboardButton Single(KeyboardButton button) =>
        Assert.IsType<InlineKeyboardMarkup>(TelegramKeyboard.ToMarkup(new InlineKeyboard([[button]]))).InlineKeyboard.Single().Single();

    [Fact]
    public void ToMarkup_ForInlineKeyboard_KeepsRowsTextsAndData()
    {
        // Arrange
        var keyboard = new InlineKeyboard([
            [new KeyboardButton("−", "n:DigestSize:6"), new KeyboardButton("+", "n:DigestSize:8")],
            [new KeyboardButton("Назад", "m")],
        ]);

        // Act
        var markup = Assert.IsType<InlineKeyboardMarkup>(TelegramKeyboard.ToMarkup(keyboard));

        // Assert
        Assert.Equivalent(
            new[] { new[] { ("−", "n:DigestSize:6"), ("+", "n:DigestSize:8") }, new[] { ("Назад", "m") } },
            markup.InlineKeyboard.Select(r => r.Select(b => (b.Text, b.CallbackData)).ToArray()).ToArray(),
            strict: true);
    }

    [Fact]
    public void ToMarkup_ForMiniAppButton_OpensWebAppWithoutCallbackData()
    {
        // Arrange
        var url = new Uri("https://func-signal.azurewebsites.net/api/telegram/login?a=x&s=code");

        // Act
        var button = Single(KeyboardButton.OpenWebApp("Ввести код", url));

        // Assert
        Assert.Equal(url.AbsoluteUri, button.WebApp?.Url);
        Assert.Null(button.CallbackData);
    }

    [Theory]
    [InlineData(ButtonStyle.Success, KeyboardButtonStyle.Success)]
    [InlineData(ButtonStyle.Danger, KeyboardButtonStyle.Danger)]
    [InlineData(ButtonStyle.Primary, KeyboardButtonStyle.Primary)]
    public void ToMarkup_WhenButtonHasStyle_ColorsIt(ButtonStyle style, KeyboardButtonStyle expected)
    {
        // Act
        var button = Single(new KeyboardButton("Так", "yes", style));

        // Assert
        Assert.Equal((expected, "yes", "Так"), (button.Style!.Value, button.CallbackData, button.Text));
    }

    [Fact]
    public void ToMarkup_WhenButtonHasNoStyle_LeavesColorToApp()
    {
        // Act
        var button = Single(new KeyboardButton("Так", "yes"));

        // Assert
        Assert.Null(button.Style);
    }

    [Fact]
    public void ToMarkup_ForReplyKeyboard_HidesItAfterTapAndFitsItToButtons()
    {
        // Act
        var markup = Assert.IsType<ReplyKeyboardMarkup>(TelegramKeyboard.ToMarkup(ReplyKeyboard.Of(["@one", "@two", "@three"])));

        // Assert
        Assert.Equal([["@one", "@two"], ["@three"]], markup.Keyboard.Select(r => r.Select(b => b.Text).ToList()).ToList());
        Assert.True(markup.OneTimeKeyboard);
        Assert.True(markup.ResizeKeyboard);
    }

    [Fact]
    public void ToMarkup_WhenChoicesAreRemoved_SendsKeyboardRemoval()
    {
        // Act
        var markup = TelegramKeyboard.ToMarkup(ReplyKeyboard.Remove);

        // Assert
        Assert.IsType<ReplyKeyboardRemove>(markup);
    }

    [Fact]
    public void ToMarkup_WhenInlineKeyboardIsEmpty_ReturnsNoMarkup()
    {
        // Act
        var markup = TelegramKeyboard.ToMarkup(InlineKeyboard.Empty);

        // Assert
        Assert.Null(markup);
    }
}
