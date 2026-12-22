using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Embeddings;
using OpenAI.Responses;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;

namespace PostAgent.Shared.Ai.Infrastructure;

// Every model client of the app. What is particular to OpenAI stays here, so the features know only IChatClient and IEmbeddingGenerator.
// The options parameter lets a test put its own transport under the real client.
public static class OpenAIClients
{
    // Chat Completions with strict JSON schemas, for scoring and the digest.
    public static IChatClient CreateScoringClient(AgentOptions settings, OpenAIClientOptions? options = null) =>
        Client(settings, options).GetChatClient(settings.OpenAIModel).AsIChatClient();

    // The Responses API, not Chat Completions: OpenAI rejects function tools together with reasoning on /v1/chat/completions (HTTP 400, ADR-0011).
    public static IChatClient CreateChatClient(AgentOptions settings, OpenAIClientOptions? options = null) =>
        Client(settings, options).GetResponsesClient().AsIChatClient(settings.OpenAIChatModel)
            .AsBuilder()
            .ConfigureOptions(o => o.RawRepresentationFactory = _ => NothingStored())
            .Build();

    public static IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(AgentOptions settings) =>
        new EmbeddingClient(PostVectors.Model, settings.OpenAIApiKey).AsIEmbeddingGenerator();

    private static OpenAIClient Client(AgentOptions settings, OpenAIClientOptions? options) =>
        new(new ApiKeyCredential(settings.OpenAIApiKey), options);

    // The conversation is ours (the blob), not OpenAI's: without this the Responses API returns a response id that the agent framework
    // takes for server-side history and refuses to combine with our own. With nothing stored on their side, the hidden reasoning
    // must come back encrypted so that it can be sent along with the next request after a tool call.
    private static CreateResponseOptions NothingStored() => new()
    {
        StoredOutputEnabled = false,
        IncludedProperties = { IncludedResponseProperty.ReasoningEncryptedContent },
    };
}
