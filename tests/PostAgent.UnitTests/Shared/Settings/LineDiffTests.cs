using PostAgent.Shared.Settings;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class LineDiffTests
{
    [Fact]
    public void Compare_WhenLineChanged_ShowsItRemovedAndAddedAndLeavesRestOut()
    {
        // Act
        var changes = LineDiff.Compare("one\ntwo\nthree", "one\n2\nthree");

        // Assert
        Assert.Equal([(LineDiff.Mark.Removed, "two"), (LineDiff.Mark.Added, "2")], changes);
    }

    [Fact]
    public void Compare_WhenUnchangedLinesSeparateTwoChanges_ShowsThemAsOneGap()
    {
        // Act
        var changes = LineDiff.Compare("a\nsame\nsame\nc", "A\nsame\nsame\nC");

        // Assert
        Assert.Equal(
            [(LineDiff.Mark.Removed, "a"), (LineDiff.Mark.Added, "A"), (LineDiff.Mark.Gap, ""), (LineDiff.Mark.Removed, "c"), (LineDiff.Mark.Added, "C")],
            changes);
    }

    [Fact]
    public void Compare_WhenLineWasCut_ShowsOnlyRemovedLine()
    {
        // Act
        var changes = LineDiff.Compare("keep\ndrop\nkeep too", "keep\nkeep too");

        // Assert
        Assert.Equal([(LineDiff.Mark.Removed, "drop")], changes);
    }

    [Fact]
    public void Compare_WhenTextsAreEqual_ReturnsNoChanges()
    {
        // Act
        var changes = LineDiff.Compare("a\nb", "a\nb");

        // Assert
        Assert.Empty(changes);
    }

    [Fact]
    public void Compare_WhenTextsAreTooBigToAlign_ShowsThemFullyReplaced()
    {
        // Arrange
        var before = string.Join('\n', Enumerable.Range(0, 1200).Select(i => $"old {i}"));
        var after = string.Join('\n', Enumerable.Range(0, 1200).Select(i => $"new {i}"));

        // Act
        var changes = LineDiff.Compare(before, after);

        // Assert
        Assert.Equal(2400, changes.Count);
        Assert.Equal(1200, changes.Count(c => c.Mark == LineDiff.Mark.Removed));
    }
}
