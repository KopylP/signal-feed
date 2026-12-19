using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using PostAgent.Shared.Infrastructure;
using Testcontainers.Azurite;

namespace PostAgent.IntegrationTests.Azurite;

// Azurite for the integration tests: the one in AZURITE_CONNECTION_STRING when it is set (a machine without Docker
// runs `npx azurite`), otherwise a container started for the run.
public sealed class AzuriteFixture : IAsyncLifetime
{
    private const string ConnectionStringVariable = "AZURITE_CONNECTION_STRING";
    private const string Image = "mcr.microsoft.com/azure-storage/azurite:3.38.0";

    private AzuriteContainer? _container;

    public string ConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable(ConnectionStringVariable) is { Length: > 0 } connectionString)
        {
            ConnectionString = EnsureLocal(connectionString);
            return;
        }

        // The current Azure SDKs send a newer API version than Azurite knows; it serves them all the same. No usage telemetry from tests.
        _container = new AzuriteBuilder(Image).WithInMemoryPersistence().WithCommand("--skipApiVersionCheck", "--disableTelemetry").Build();
        await _container.StartAsync();
        ConnectionString = _container.GetConnectionString();
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    // ResetAsync deletes everything in the account, so a connection string from the environment must point at this
    // machine: a real storage account there by mistake would be wiped.
    public static string EnsureLocal(string connectionString)
    {
        Uri[] endpoints =
        [
            new BlobServiceClient(connectionString).Uri,
            new QueueServiceClient(connectionString).Uri,
            new TableServiceClient(connectionString).Uri,
        ];

        return endpoints.All(endpoint => endpoint.IsLoopback)
            ? connectionString
            : throw new InvalidOperationException(
                $"{ConnectionStringVariable} must point at an Azurite on this machine: the tests delete every container, queue and table in it.");
    }

    public BlobServiceClient CreateBlobServiceClient() => new(ConnectionString);

    // With the production options, so a test reads and writes messages exactly as the Functions trigger does.
    public QueueClient CreateQueueClient(string name) => new(ConnectionString, name, StorageServices.QueueOptions());

    public TableServiceClient CreateTableServiceClient() => new(ConnectionString);

    // Every test starts from an empty account: no test sees the containers, queues or tables of another.
    public async Task ResetAsync(CancellationToken ct)
    {
        var blobs = CreateBlobServiceClient();
        await foreach (var container in blobs.GetBlobContainersAsync(cancellationToken: ct))
        {
            await blobs.DeleteBlobContainerAsync(container.Name, cancellationToken: ct);
        }

        var queues = new QueueServiceClient(ConnectionString);
        await foreach (var queue in queues.GetQueuesAsync(cancellationToken: ct))
        {
            await queues.DeleteQueueAsync(queue.Name, ct);
        }

        var tables = CreateTableServiceClient();
        await foreach (var table in tables.QueryAsync(cancellationToken: ct))
        {
            await tables.DeleteTableAsync(table.Name, ct);
        }
    }
}
