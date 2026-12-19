using PostAgent.Shared.Settings;

namespace PostAgent.TestKit;

public static class EffectiveOptionsFactory
{
    // A mock, so a test can also verify how many snapshots a run takes.
    public static Mock<IEffectiveOptions> From(AgentOptions options)
    {
        var effective = new Mock<IEffectiveOptions>();
        effective.Setup(o => o.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(options);
        effective.Setup(o => o.GetFreshAsync(It.IsAny<CancellationToken>())).ReturnsAsync(options);
        return effective;
    }
}
