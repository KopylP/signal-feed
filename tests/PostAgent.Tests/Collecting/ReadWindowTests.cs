using PostAgent.Collecting;
using PostAgent.Shared.Settings;
using static PostAgent.Tests.TestData;

namespace PostAgent.Tests.Collecting;

public sealed class ReadWindowTests
{
    private static readonly AgentOptions Settings = new() { FirstRunLookbackHours = 24, RetentionDays = 2 };

    [Fact]
    public void A_new_source_starts_the_first_run_lookback_back()
    {
        Assert.Equal(Now.AddHours(-24), ReadWindow.Start(lastPostId: 0, Now, Settings));
    }

    [Fact]
    public void A_known_source_reads_the_gap_after_an_outage_only_as_far_as_the_retention()
    {
        Assert.Equal(Now.AddDays(-2), ReadWindow.Start(lastPostId: 500, Now, Settings));
    }
}
