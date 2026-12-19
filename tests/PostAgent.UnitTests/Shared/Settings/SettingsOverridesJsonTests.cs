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

    [Fact]
    public void TryRead_WhenWrittenWithEveryField_ReadsThemBack()
    {
        // Arrange
        var expires = new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);
        var original = new SettingsOverrides(
            new Dictionary<string, string> { ["DigestSize"] = "9" },
            [new SourceEntry("news", true), new SourceEntry("fresh", false)],
            ["news"],
            new PendingInput("Sources", "add", 42, expires),
            [1L, 2L, 3L]);

        // Act
        var ok = SettingsOverridesJson.TryRead(SettingsOverridesJson.Write(original), out var read);

        // Assert
        Assert.True(ok);
        Assert.Equal("9", read.Values["DigestSize"]);
        Assert.Equal([new SourceEntry("news", true), new SourceEntry("fresh", false)], read.Sources);
        Assert.Equal(["news"], read.AlertSources);
        Assert.Equal(new PendingInput("Sources", "add", 42, expires), read.Pending);
        Assert.Equal([1L, 2L, 3L], read.HandledUpdateIds);
    }

    [Fact]
    public void TryRead_WhenWrittenEmpty_KeepsListsUnset()
    {
        // Act
        var ok = SettingsOverridesJson.TryRead(SettingsOverridesJson.Write(SettingsOverrides.Empty), out var read);

        // Assert
        Assert.True(ok);
        Assert.Empty(read.Values);
        Assert.Null(read.Sources);
        Assert.Null(read.AlertSources);
        Assert.Null(read.Pending);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("null")]
    public void TryRead_WhenJsonIsBroken_ReturnsFalse(string json)
    {
        // Act
        var ok = SettingsOverridesJson.TryRead(json, out _);

        // Assert
        Assert.False(ok);
    }
}
