using PostAgent.Shared.Notifications;

namespace PostAgent.UnitTests.Shared.Notifications;

public sealed class TelegramMessageBuilderTests
{
    [Fact]
    public void Build_WhenBlocksFit_JoinsThemIntoOneMessageWithBlankLines()
    {
        // Arrange
        var builder = new TelegramMessageBuilder(100).Add("intro").Section("H", ["a", "b"]);

        // Act
        var messages = builder.Build();

        // Assert
        Assert.Equal(["intro\n\nH\n\na\n\nb"], messages);
    }

    [Fact]
    public void Build_WhenSectionHasNoBlocks_LeavesItOut()
    {
        // Arrange
        var builder = new TelegramMessageBuilder(100).Add("intro").Section("H", []);

        // Act
        var messages = builder.Build();

        // Assert
        Assert.Equal(["intro"], messages);
    }

    [Fact]
    public void Build_WhenBlockDoesNotFit_StartsNewMessageAndRepeatsSectionHeader()
    {
        // Arrange
        var block = new string('x', 30);
        var builder = new TelegramMessageBuilder(50).Section("H", [block, block]);

        // Act
        var messages = builder.Build();

        // Assert
        Assert.Equal([$"H\n\n{block}", $"H (далі)\n\n{block}"], messages);
        Assert.All(messages, m => Assert.True(m.Length <= 50));
    }

    [Fact]
    public void Build_WhenNothingWasAdded_ReturnsNoMessages()
    {
        // Act
        var messages = new TelegramMessageBuilder(100).Build();

        // Assert
        Assert.Empty(messages);
    }
}
