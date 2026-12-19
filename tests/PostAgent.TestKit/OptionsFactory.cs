using PostAgent.Shared.Settings;

namespace PostAgent.TestKit;

public static class OptionsFactory
{
    public static AgentOptions Default(Action<AgentOptions>? configure = null)
    {
        var options = new AgentOptions();
        configure?.Invoke(options);
        return options;
    }
}
