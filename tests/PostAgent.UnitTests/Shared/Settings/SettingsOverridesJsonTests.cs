using PostAgent.Shared.Settings;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SettingsOverridesJsonTests
{
    [Fact]
    public void TryRead_WhenWrittenWithTopics_ReadsThemBack()
    {
        // Arrange
        var written = SettingsOverridesJson.Write(SettingsOverrides.Empty with { Watches = ["a b"] });

        // Act
        var ok = SettingsOverridesJson.TryRead(written, out var read);

        // Assert
        Assert.True(ok);
        Assert.Equal(["a b"], read.Watches);
    }

    [Fact]
    public void TryRead_WhenBlobPredatesTopics_ReadsWithoutThem()
    {
        // Act
        var ok = SettingsOverridesJson.TryRead("{\"values\":{}}", out var read);

        // Assert
        Assert.True(ok);
        Assert.Null(read.Watches);
    }
}
