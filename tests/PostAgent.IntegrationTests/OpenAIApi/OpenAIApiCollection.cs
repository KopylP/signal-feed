namespace PostAgent.IntegrationTests.OpenAIApi;

// One OpenAI stub for every test class in the collection; its tests run one after another, never in parallel against it.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class OpenAIApiCollection : ICollectionFixture<OpenAIApiStub>
{
    public const string Name = "OpenAIApi";
}
