using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using PostAgent.Digest.Infrastructure;
using PostAgent.Scoring.Infrastructure;

namespace PostAgent.UnitTests.Shared;

// OpenAI strict structured output accepts a "$ref" only when it points into "$defs". A type used in two places of the schema makes the
// generator point the second use at the first one ("#/properties/..."), and OpenAI answers 400. A mocked chat client cannot see it.
public sealed partial class ModelSchemaTests
{
    [GeneratedRegex("\"\\$ref\"\\s*:\\s*\"([^\"]+)\"")]
    private static partial Regex RefPattern();

    [Theory]
    [InlineData(typeof(DigestSummary))]
    [InlineData(typeof(ScoredPosts))]
    public void CreateJsonSchema_ForResponseType_ReferencesOnlyDefinitions(Type type)
    {
        // Act
        var schema = AIJsonUtilities.CreateJsonSchema(type, serializerOptions: AIJsonUtilities.DefaultOptions).GetRawText();

        // Assert
        Assert.All(RefPattern().Matches(schema).Select(m => m.Groups[1].Value), reference => Assert.StartsWith("#/$defs/", reference));
    }
}
