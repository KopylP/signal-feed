using PostAgent.Shared.Posts;
using PostAgent.TestKit;

namespace PostAgent.UnitTests;

// Any is the source of every value a test does not depend on (ADR-0033): a wrong range would make whole test classes pass or fail by chance.
public sealed class AnyTests
{
    private const int Draws = 500;

    [Fact]
    public void Int_ForManyDraws_StaysWithinBothBoundsAndReachesThem()
    {
        // Act
        var values = Enumerable.Range(0, Draws).Select(_ => Any.Int(10, 13)).ToHashSet();

        // Assert
        Assert.Equal([10, 11, 12, 13], values.Order());
    }

    [Fact]
    public void Double_ForManyDraws_StaysWithinBounds()
    {
        // Act
        var values = Enumerable.Range(0, Draws).Select(_ => Any.Double(0.5, 0.75)).ToList();

        // Assert
        Assert.All(values, v => Assert.InRange(v, 0.5, 0.75));
    }

    [Fact]
    public void Int_WhenBoundsAreEqual_ReturnsThatValue()
    {
        // Act
        var value = Any.Int(7, 7);

        // Assert
        Assert.Equal(7, value);
    }

    [Fact]
    public void String_Always_StartsWithPrefixAndDiffersEachTime()
    {
        // Act
        var first = Any.String("source");

        // Assert
        Assert.StartsWith("source", first, StringComparison.Ordinal);
        Assert.NotEqual(first, Any.String("source"));
    }

    [Fact]
    public void Except_ForManyDraws_NeverReturnsExcludedValue()
    {
        // Act
        var values = Enumerable.Range(0, Draws).Select(_ => Any.Except(PostStatus.Sent)).ToList();

        // Assert
        Assert.DoesNotContain(PostStatus.Sent, values);
    }

    [Fact]
    public void OneOf_ForManyDraws_ReturnsOnlyGivenValuesAndEachOfThem()
    {
        // Act
        var values = Enumerable.Range(0, Draws).Select(_ => Any.OneOf("a", "b")).ToHashSet();

        // Assert
        Assert.Equal(["a", "b"], values.Order());
    }
}
