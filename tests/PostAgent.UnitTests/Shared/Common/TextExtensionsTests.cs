using PostAgent.Shared.Common;

namespace PostAgent.UnitTests.Shared.Common;

public sealed class TextExtensionsTests
{
    [Theory]
    [InlineData("abc", 5, "…", "abc")]
    [InlineData("abcdef", 3, "…", "abc…")]
    [InlineData("ab😀cd", 3, "", "ab")]
    [InlineData("ab😀cd", 3, "…", "ab…")]
    public void Truncate_ForLength_CutsWithoutSplittingSurrogatePairAndAddsSuffix(string text, int length, string suffix, string expected)
    {
        // 😀 takes two positions (2 and 3): a cut at 3 would split it.
        // Act
        var truncated = text.Truncate(length, suffix);

        // Assert
        Assert.Equal(expected, truncated);
    }
}
