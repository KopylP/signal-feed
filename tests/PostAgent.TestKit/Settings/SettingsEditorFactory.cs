using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Shared.Settings;
using PostAgent.Shared.Topics;

namespace PostAgent.TestKit.Settings;

// The real editor (it is a concrete class) over a store the test controls; everything else it needs is a quiet mock.
public static class SettingsEditorFactory
{
    public static SettingsEditor Create(IOverridesStore store, AgentOptions? options = null, IEffectiveOptions? effective = null,
        ITopicsToFollowQueue? topicsToFollow = null)
    {
        var app = Microsoft.Extensions.Options.Options.Create(options ?? OptionsFactory.Default());
        return new SettingsEditor(store, app, effective ?? EffectiveOptionsFactory.From(app.Value).Object,
            new OverridesChanges(app, PromptsFactory.Library), topicsToFollow ?? Mock.Of<ITopicsToFollowQueue>(),
            NullLogger<SettingsEditor>.Instance);
    }
}
