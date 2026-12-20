using Microsoft.Extensions.Options;
using PostAgent.Shared.Notifications;
using PostAgent.TestKit;
using Telegram.Bot.Types.Enums;

namespace PostAgent.UnitTests.Shared.Notifications;

public sealed class ChatResolverTests
{
    private static readonly long Owner = TestChats.Owner;
    private static readonly long SecondChat = TestChats.Other();

    private readonly Mock<IChatBindingStore> _bindings = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ChatResolver Resolver(long configured = 0, params long[] bound)
    {
        _bindings.Setup(b => b.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(bound);
        return new ChatResolver(Options.Create(OptionsFactory.Default(o => o.TelegramChatId = configured)), _bindings.Object);
    }

    [Fact]
    public async Task GetChatIdsAsync_WhenNoChatIsConfigured_ReturnsEveryBoundChat()
    {
        // Act
        var chats = await Resolver(bound: [Owner, SecondChat]).GetChatIdsAsync(Ct);

        // Assert
        Assert.Equal([Owner, SecondChat], chats);
    }

    [Fact]
    public async Task GetChatIdsAsync_WhenChatIsConfigured_ReturnsOnlyItWithoutReadingBindings()
    {
        // Arrange
        var configured = Any.Of<long>();

        // Act
        var chats = await Resolver(configured, Owner, SecondChat).GetChatIdsAsync(Ct);

        // Assert
        Assert.Equal([configured], chats);
        _bindings.Verify(b => b.GetAllAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task IsBoundAsync_WhenChatIsInList_ReturnsTrue()
    {
        // Act
        var bound = await Resolver(bound: [Owner, SecondChat]).IsBoundAsync(SecondChat, Ct);

        // Assert
        Assert.True(bound);
    }

    [Fact]
    public async Task IsBoundAsync_WhenChatIsNotInList_ReturnsFalse()
    {
        // Act
        var bound = await Resolver(bound: [Owner]).IsBoundAsync(SecondChat, Ct);

        // Assert
        Assert.False(bound);
    }

    [Fact]
    public async Task RequireChatIdsAsync_WhenNothingIsBound_ThrowsNamingStartCommand()
    {
        // Act
        var require = () => Resolver().RequireChatIdsAsync(Ct);

        // Assert
        Assert.Contains("/start", (await Assert.ThrowsAsync<InvalidOperationException>(require)).Message);
    }

    [Theory]
    [InlineData(true, ChatType.Private, true)]
    [InlineData(false, ChatType.Private, false)]
    [InlineData(true, ChatType.Group, false)]
    [InlineData(true, ChatType.Supergroup, false)]
    public async Task ServesAsync_ForChat_ServesOnlyBoundPrivateChat(bool boundChat, ChatType type, bool expected)
    {
        // Arrange
        var chatId = boundChat ? Owner : SecondChat;

        // Act
        var serves = await Resolver(bound: [Owner]).ServesAsync(new Telegram.Bot.Types.Chat { Id = chatId, Type = type }, Ct);

        // Assert
        Assert.Equal(expected, serves);
    }
}
