using PostAgent.Shared.Common;

namespace PostAgent.UnitTests.Shared.Common;

public sealed class SecretComparisonTests
{
    [Fact]
    public void Matches_WhenValuesAreEqual_ReturnsTrue()
    {
        // Act
        var matches = SecretComparison.Matches("correct-horse", "correct-horse");

        // Assert
        Assert.True(matches);
    }

    [Theory]
    [InlineData("wrong")]
    [InlineData("correct-horse ")]
    [InlineData("CORRECT-HORSE")]
    [InlineData("")]
    [InlineData(null)]
    public void Matches_WhenValueDiffersOrIsMissing_ReturnsFalse(string? actual)
    {
        // Act
        var matches = SecretComparison.Matches("correct-horse", actual);

        // Assert
        Assert.False(matches);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Matches_WhenSecretIsUnset_ReturnsFalseEvenForEmptyValue(string? actual)
    {
        // Act
        var matches = SecretComparison.Matches("", actual);

        // Assert
        Assert.False(matches);
    }
}
