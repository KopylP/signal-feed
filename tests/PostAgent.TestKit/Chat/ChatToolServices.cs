using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Chat;
using PostAgent.Chat.Agent;
using PostAgent.Chat.Agent.Tools;
using PostAgent.Chat.Memory;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Feedback;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;
using PostAgent.Shared.Stats;
using PostAgent.Shared.Topics;
using PostAgent.TestKit.Settings;

namespace PostAgent.TestKit.Chat;

// The chat tools as production registers them (AddChatTools), with the real settings classes over mocked stores.
// A test sets up the mock it needs before it builds the tools; the overrides store starts empty and accepts every save.
public sealed class ChatToolServices
{
    public ChatToolServices(AgentOptions? options = null)
    {
        Options = options ?? OptionsFactory.Valid();
        Overrides.Setup(s => s.LoadAsync(It.IsAny<CancellationToken>())).ReturnsAsync((OverridesHandle?)null);
        Overrides.Setup(s => s.TrySaveAsync(It.IsAny<OverridesHandle?>(), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Memory.Setup(s => s.ListAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Posts.Setup(p => p.GetAsync(It.IsAny<IEnumerable<PostRef>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    public AgentOptions Options { get; }

    public FakeTimeProvider Time { get; } = new(TestClock.Now);

    public Mock<IOverridesStore> Overrides { get; } = new();

    public Mock<IPostRepository> Posts { get; } = new();

    public Mock<IDailyStatsStore> Stats { get; } = new();

    public Mock<IFeedbackStore> Feedback { get; } = new();

    public Mock<IReaderMemoryStore> Memory { get; } = new();

    public Mock<IChatStateStore> Chats { get; } = new();

    public Mock<ITopicsToFollowQueue> TopicsToFollow { get; } = new();

    public IEffectiveOptions Effective => new EffectiveOptions(Overrides.Object, Microsoft.Extensions.Options.Options.Create(Options), Time, NullLogger<EffectiveOptions>.Instance);

    public SettingsEditor Editor => SettingsEditorFactory.Create(Overrides.Object, Options, Effective, TopicsToFollow.Object);

    public SettingsProposals Proposals => SettingsProposalsFactory.Create(Overrides.Object, Options, Effective, Chats.Object);

    public ReaderMemory ReaderMemory => new(Memory.Object, Effective, Time, NullLogger<ReaderMemory>.Instance);

    public ChatToolFactory Factory()
    {
        var editor = Editor;
        var proposals = Proposals;
        var tools = new ServiceCollection()
            .AddSingleton(editor).AddSingleton(proposals).AddSingleton(Effective).AddSingleton(PromptsFactory.Library)
            .AddSingleton(Overrides.Object).AddSingleton(ReaderMemory).AddSingleton(Posts.Object).AddSingleton(Stats.Object)
            .AddSingleton(Microsoft.Extensions.Options.Options.Create(Options)).AddSingleton<TimeProvider>(Time).AddSingleton(Feedback.Object)
            .AddLogging()
            .AddChatTools().BuildServiceProvider().GetServices<IChatTool>();
        return new ChatToolFactory(tools, proposals, editor);
    }

    // A tool that only plans, or only reads, never writes the settings.
    public void VerifyNothingSaved() =>
        Overrides.Verify(s => s.TrySaveAsync(It.IsAny<OverridesHandle?>(), It.IsAny<SettingsOverrides>(), It.IsAny<CancellationToken>()), Times.Never);

    // The overrides each save tried to write, in order.
    public IReadOnlyList<SettingsOverrides> Saved() =>
        Overrides.Invocations
            .Where(i => i.Method.Name == nameof(IOverridesStore.TrySaveAsync))
            .Select(i => i.Argument<SettingsOverrides>(1))
            .ToList();

    // The stored overrides (etag "1"); saves keep succeeding.
    public void SetupStored(SettingsOverrides current) =>
        Overrides.Setup(s => s.LoadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new OverridesHandle(current, "1", Unreadable: false));

    // The tools of one question of this chat, and the turn they write into.
    public (ChatTurn Turn, IReadOnlyList<AIFunction> Tools) Turn(long? chatId = null)
    {
        var factory = Factory();
        var turn = factory.NewTurn(chatId ?? TestChats.Owner);
        return (turn, factory.Create(turn));
    }
}
