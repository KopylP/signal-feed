using Microsoft.Extensions.Options;
using PostAgent.Shared.Notifications;

namespace PostAgent.TestKit;

// ChatResolver is sealed, so tests use the real one over a mocked binding store.
public static class ChatResolverFactory
{
    public static ChatResolver For(params long[] boundChats)
    {
        var store = new Mock<IChatBindingStore>();
        store.Setup(s => s.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(boundChats);
        return new ChatResolver(Options.Create(OptionsFactory.Default()), store.Object);
    }
}
