namespace PostAgent.IntegrationTests.Azurite;

// One Azurite for every test class in the collection; its tests run one after another, never in parallel against it.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AzuriteCollection : ICollectionFixture<AzuriteFixture>
{
    public const string Name = "Azurite";
}
