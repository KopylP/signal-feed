namespace PostAgent.IntegrationTests.Azurite;

// No collection: these tests only read a connection string and never reach Azurite.
public sealed class AzuriteFixtureTests
{
    [Theory]
    [InlineData("UseDevelopmentStorage=true")]
    [InlineData("DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;BlobEndpoint=http://127.0.0.1:10000/devstoreaccount1;QueueEndpoint=http://127.0.0.1:10001/devstoreaccount1;TableEndpoint=http://127.0.0.1:10002/devstoreaccount1;")]
    [InlineData("DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;BlobEndpoint=http://localhost:10000/devstoreaccount1;QueueEndpoint=http://localhost:10001/devstoreaccount1;TableEndpoint=http://localhost:10002/devstoreaccount1;")]
    public void EnsureLocal_WhenEveryEndpointIsOnThisMachine_ReturnsConnectionString(string connectionString)
    {
        // Act
        var result = AzuriteFixture.EnsureLocal(connectionString);

        // Assert
        Assert.Equal(connectionString, result);
    }

    [Theory]
    [InlineData("DefaultEndpointsProtocol=https;AccountName=stprod;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;EndpointSuffix=core.windows.net")]
    [InlineData("DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;BlobEndpoint=http://127.0.0.1:10000/devstoreaccount1;QueueEndpoint=https://stprod.queue.core.windows.net;TableEndpoint=http://127.0.0.1:10002/devstoreaccount1;")]
    public void EnsureLocal_WhenAnEndpointIsRemote_ThrowsBecauseResetWouldWipeIt(string connectionString)
    {
        // Act
        var error = Record.Exception(() => AzuriteFixture.EnsureLocal(connectionString));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Contains("AZURITE_CONNECTION_STRING", error.Message);
    }
}
