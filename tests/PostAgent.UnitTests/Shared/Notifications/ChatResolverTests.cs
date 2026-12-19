using Microsoft.Extensions.Options;
using PostAgent.Shared.Notifications;
using PostAgent.TestKit;
using Telegram.Bot.Types.Enums;

namespace PostAgent.UnitTests.Shared.Notifications;

public sealed class ChatResolverTests
{
    private const long Owner = TestChats.Owner;
    private const long SecondChat = 43;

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
        // Act
        var chats = await Resolver(configured: 7, Owner, SecondChat).GetChatIdsAsync(Ct);

        // Assert
        Assert.Equal([7L], chats);
        _bindings.Verify(b => b.GetAllAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(SecondChat, true)]
    [InlineData(44, false)]
    public async Task IsBoundAsync_ForChat_TellsWhetherItIsInList(long chatId, bool expected)
    {
        // Act
        var bound = await Resolver(bound: [Owner, SecondChat]).IsBoundAsync(chatId, Ct);

        // Assert
        Assert.Equal(expected, bound);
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
    [InlineData(Owner, ChatType.Private, true)]
    [InlineData(SecondChat, ChatType.Private, false)]
    [InlineData(Owner, ChatType.Group, false)]
    [InlineData(Owner, ChatType.Supergroup, false)]
    public async Task ServesAsync_ForChat_ServesOnlyBoundPrivateChat(long chatId, ChatType type, bool expected)
    {
        // Act
        var serves = await Resolver(bound: [Owner]).ServesAsync(new Telegram.Bot.Types.Chat { Id = chatId, Type = type }, Ct);

        // Assert
        Assert.Equal(expected, serves);
    }
}
