using PostAgent.Shared.Posts;

namespace PostAgent.UnitTests.Shared.Posts;

public sealed class PostVectorsTests
{
    [Theory]
    [InlineData(new float[] { 1, 0 }, new float[] { 2, 0 }, 1.0)]
    [InlineData(new float[] { 1, 0 }, new float[] { 0, 3 }, 0.0)]
    [InlineData(new float[] { 1, 1 }, new float[] { -1, -1 }, -1.0)]
    public void Similarity_ForStoredVector_IsCosineWithOther(float[] stored, float[] other, double expected)
    {
        // Act
        var similarity = PostVectors.Similarity(PostVectors.ToBytes(stored), other);

        // Assert
        Assert.Equal(expected, similarity, precision: 6);
    }

    [Fact]
    public void Similarity_WhenVectorIsMissingOrOfAnotherSize_IsZero()
    {
        // Arrange
        var stored = PostVectors.ToBytes([1f, 0f]);

        // Act
        var similarities = new[]
        {
            PostVectors.Similarity(null, [1f, 0f]),
            PostVectors.Similarity(stored, [1f, 0f, 0f]),
            PostVectors.Similarity(stored, (byte[]?)null),
        };

        // Assert
        Assert.All(similarities, s => Assert.Equal(0, s));
    }
}
