namespace PostAgent.IntegrationTests.TelegramApi;

// One Bot API stub for every test class in the collection; its tests run one after another, never in parallel against it.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TelegramApiCollection : ICollectionFixture<TelegramBotApiStub>
{
    public const string Name = "TelegramApi";
}
