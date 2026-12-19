using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.SettingsMenu;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.TestKit.Settings;

namespace PostAgent.TestKit.SettingsMenu;

// The menu's concrete classes (controller, state, editor, proposals) over the store and the panel the test controls.
public static class SettingsMenuFactory
{
    public static MenuState Menu(IOverridesStore store, AgentOptions? options = null) =>
        new(SettingsEditorFactory.Create(store, options ?? OptionsFactory.Valid()));

    public static MenuController Controller(IOverridesStore store, ITelegramPanel panel, TimeProvider time, AgentOptions? options = null)
    {
        options ??= OptionsFactory.Valid();
        var effective = EffectiveOptionsFactory.From(options).Object;
        return new MenuController(SettingsEditorFactory.Create(store, options, effective), SettingsProposalsFactory.Create(store, options, effective),
            Menu(store, options), effective, store, Microsoft.Extensions.Options.Options.Create(options), panel, time, NullLogger<MenuController>.Instance);
    }
}
