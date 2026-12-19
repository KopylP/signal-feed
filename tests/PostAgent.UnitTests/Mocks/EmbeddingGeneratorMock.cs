using Microsoft.Extensions.AI;
using PostAgent.Shared.Posts;

namespace PostAgent.UnitTests.Mocks;

public static class EmbeddingGeneratorMock
{
    // A text listed here gets its vector (padded to PostVectors.Dimensions); any other text gets one of its own, orthogonal to the rest.
    public static void SetupVectors(this Mock<IEmbeddingGenerator<string, Embedding<float>>> embeddings, Dictionary<string, float[]>? vectors = null) =>
        embeddings.Setup(e => e.GenerateAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<EmbeddingGenerationOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<string> texts, EmbeddingGenerationOptions? _, CancellationToken _) =>
                new GeneratedEmbeddings<Embedding<float>>(texts.Select(t => new Embedding<float>(VectorFor(t, vectors)))));

    public static void SetupFailure(this Mock<IEmbeddingGenerator<string, Embedding<float>>> embeddings, Exception failure) =>
        embeddings.Setup(e => e.GenerateAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<EmbeddingGenerationOptions?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

    public static void VerifyNeverCalled(this Mock<IEmbeddingGenerator<string, Embedding<float>>> embeddings) =>
        embeddings.Verify(e => e.GenerateAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<EmbeddingGenerationOptions?>(), It.IsAny<CancellationToken>()), Times.Never);

    private static float[] VectorFor(string text, Dictionary<string, float[]>? vectors)
    {
        if (vectors?.TryGetValue(text, out var set) == true)
        {
            return [.. set, .. new float[PostVectors.Dimensions - set.Length]];
        }

        var own = new float[PostVectors.Dimensions];
        own[(int)((uint)StringComparer.Ordinal.GetHashCode(text) % PostVectors.Dimensions)] = 1;
        return own;
    }
}
