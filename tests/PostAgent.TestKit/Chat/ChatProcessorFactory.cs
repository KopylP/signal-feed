using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Chat.Agent;
using PostAgent.Chat.Answering;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.TestKit.Settings;

namespace PostAgent.TestKit.Chat;

// The real processor and delivery (concrete classes) over the mocks the test controls.
public static class ChatProcessorFactory
{
    public static ChatProcessor Create(IChatStateStore state, IChatAgent agent, ITelegramNotifier notifier, IChatImages? images = null,
        IOverridesStore? overrides = null, ITelegramPanel? panel = null) =>
        new(state, agent, new ChatDelivery(notifier, new FakeTimeProvider(TestClock.Now), NullLogger<ChatDelivery>.Instance),
            SettingsProposalSenderFactory.Create(overrides ?? Mock.Of<IOverridesStore>(), panel ?? Mock.Of<ITelegramPanel>(), state),
            images ?? Mock.Of<IChatImages>(), NullLogger<ChatProcessor>.Instance);
}
