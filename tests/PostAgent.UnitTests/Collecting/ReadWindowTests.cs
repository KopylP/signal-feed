using PostAgent.Collecting;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Collecting;

public sealed class ReadWindowTests
{
    private static readonly AgentOptions Settings = OptionsFactory.Default(o =>
    {
        o.FirstRunLookbackHours = 24;
        o.RetentionDays = 2;
    });

    [Fact]
    public void Start_WhenSourceIsNew_ReturnsFirstRunLookback()
    {
        // Act
        var start = ReadWindow.Start(lastPostId: 0, TestClock.Now, Settings);

        // Assert
        Assert.Equal(TestClock.Now.AddHours(-24), start);
    }

    [Fact]
    public void Start_WhenSourceIsKnown_ReturnsRetentionSoGapAfterOutageIsReadNoFurther()
    {
        // Act
        var start = ReadWindow.Start(lastPostId: 500, TestClock.Now, Settings);

        // Assert
        Assert.Equal(TestClock.Now.AddDays(-2), start);
    }
}
