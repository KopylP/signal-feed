using PostAgent.Shared.Notifications;

namespace PostAgent.UnitTests.Shared.Notifications;

public sealed class KeyboardButtonTests
{
    [Theory]
    [InlineData(65, 'a')]
    [InlineData(33, 'я')]
    public void Constructor_WhenDataIsOver64Bytes_Throws(int length, char letter)
    {
        // 33 Cyrillic letters are 66 bytes in UTF-8: the limit counts bytes, not characters.
        // Act
        var create = () => new KeyboardButton("x", new string(letter, length));

        // Assert
        Assert.Throws<ArgumentException>(create);
    }

    [Fact]
    public void Constructor_WhenDataIsExactly64Bytes_KeepsIt()
    {
        // Act
        var button = new KeyboardButton("x", new string('a', 64));

        // Assert
        Assert.Equal(new string('a', 64), button.Data);
    }

    [Fact]
    public void OpenWebApp_WhenUrlIsNotHttps_Throws()
    {
        // Act
        var create = () => KeyboardButton.OpenWebApp("x", new Uri("http://example.com/"));

        // Assert
        Assert.Throws<ArgumentException>(create);
    }
}
