using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Chat.Answering;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;

namespace PostAgent.TestKit.Settings;

// The real sender and proposals (concrete classes) over the store and panel the test controls.
public static class SettingsProposalSenderFactory
{
    public static SettingsProposalSender Create(IOverridesStore store, ITelegramPanel panel, IChatStateStore? chats = null, AgentOptions? options = null)
    {
        options ??= OptionsFactory.Default();
        var effective = EffectiveOptionsFactory.From(options).Object;
        var proposals = SettingsProposalsFactory.Create(store, options, effective, chats);
        return new SettingsProposalSender(proposals, effective, store, panel, new FakeTimeProvider(TestClock.Now), NullLogger<SettingsProposalSender>.Instance);
    }
}
