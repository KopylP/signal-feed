using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Shared.Chat;
using PostAgent.Shared.Settings;

namespace PostAgent.TestKit.Settings;

// The real proposals (a concrete class) and the real editor under them, over the store the test controls.
public static class SettingsProposalsFactory
{
    public static SettingsProposals Create(IOverridesStore store, AgentOptions? options = null, IEffectiveOptions? effective = null, IChatStateStore? chats = null)
    {
        options ??= OptionsFactory.Valid();
        effective ??= EffectiveOptionsFactory.From(options).Object;
        return new SettingsProposals(SettingsEditorFactory.Create(store, options, effective),
            new OverridesChanges(Microsoft.Extensions.Options.Options.Create(options), PromptsFactory.Library), store, chats ?? Mock.Of<IChatStateStore>(),
            NullLogger<SettingsProposals>.Instance);
    }
}
