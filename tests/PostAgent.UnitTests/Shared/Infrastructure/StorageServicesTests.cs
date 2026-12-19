using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.UnitTests.Shared.Infrastructure;

public sealed class StorageServicesTests
{
    private static ServiceProvider Build(Dictionary<string, string?> settings) =>
        new ServiceCollection().AddStorage(new ConfigurationBuilder().AddInMemoryCollection(settings).Build()).BuildServiceProvider();

    [Fact]
    public void AddStorage_WhenAccountNameIsSet_UsesItOverConnectionStringWithoutKey()
    {
        // The Azure platform can leave a connection string with an empty AccountKey next to the identity-based setting.
        // Arrange
        using var provider = Build(new()
        {
            ["AzureWebJobsStorage"] = "DefaultEndpointsProtocol=https;AccountName=acct;AccountKey=;EndpointSuffix=core.windows.net",
            ["AzureWebJobsStorage:accountName"] = "acct",
        });

        // Act
        var blobs = provider.GetRequiredService<BlobServiceClient>();

        // Assert
        Assert.Equal(new Uri("https://acct.blob.core.windows.net"), blobs.Uri);
    }

    [Fact]
    public void AddStorage_WhenOnlyConnectionStringIsSet_UsesIt()
    {
        // Arrange
        using var provider = Build(new() { ["AzureWebJobsStorage"] = "UseDevelopmentStorage=true" });

        // Act
        var blobs = provider.GetRequiredService<BlobServiceClient>();

        // Assert
        Assert.Equal("devstoreaccount1", blobs.AccountName);
    }

    [Fact]
    public void AddStorage_WhenNeitherSettingIsSet_Throws()
    {
        // Act
        var build = () => Build(new());

        // Assert
        Assert.Throws<InvalidOperationException>(build);
    }
}
