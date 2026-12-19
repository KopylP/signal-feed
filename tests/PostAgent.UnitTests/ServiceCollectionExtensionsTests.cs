using System.Text.Json;
using Azure.Storage.Queues;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PostAgent.Alerts;
using PostAgent.Chat;
using PostAgent.Chat.Agent;
using PostAgent.Cleanup;
using PostAgent.Collecting;
using PostAgent.DailySummary;
using PostAgent.Deduplication;
using PostAgent.Digest;
using PostAgent.Login;
using PostAgent.Pairing;
using PostAgent.RunNow;
using PostAgent.Scoring;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Jobs;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.Shared.TelegramSession;
using PostAgent.TestKit;
using PostAgent.TopicFollowing;
using PostAgent.Webhook;

namespace PostAgent.UnitTests;

// AddPostAgent builds the same container as Program.cs; these tests build it from settings the host could start with.
public sealed class ServiceCollectionExtensionsTests
{
    // Every required setting; a new required one goes here too, or every test fails.
    private static readonly Dictionary<string, string?> ValidSettings = new()
    {
        ["AzureWebJobsStorage"] = "UseDevelopmentStorage=true",
        ["Sources"] = "News, @chat",
        ["AlertSources"] = "chat",
        ["OpenAIApiKey"] = "key",
        ["TelegramBotToken"] = "123456:ABC-DEF",
        ["TelegramChatId"] = "-1001234567890",
        ["TelegramPairingKey"] = "pairing-key-0123456789",
        ["TelegramWebhookSecret"] = "webhook_secret-token",
        ["TelegramApiId"] = "12345",
        ["TelegramApiHash"] = "hash",
        ["DigestSize"] = "6",
    };

    private static ServiceProvider Build(Action<Dictionary<string, string?>>? change = null)
    {
        var settings = new Dictionary<string, string?>(ValidSettings);
        change?.Invoke(settings);
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddPostAgent(config)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static string RepositoryFile(params string[] path) => File.ReadAllText(Path.Combine([RepositoryPaths.Root, .. path]));

    [Fact]
    public void AddPostAgent_WhenSettingsAreValid_BindsThemAndKeepsCodeDefaults()
    {
        // Arrange
        using var provider = Build();

        // Act
        var options = provider.GetRequiredService<IOptions<AgentOptions>>().Value;

        // Assert
        Assert.Equal(["news", "chat"], options.SourceList);
        Assert.Equal(["chat"], options.AlertSourceSet);
        Assert.Equal(-1001234567890, options.TelegramChatId);
        Assert.Equal(6, options.DigestSize);
        Assert.Equal(5, options.MaxItemsPerGroup);
    }

    [Theory]
    [InlineData("OpenAIApiKey", "")]
    [InlineData("ChatMaxToolCalls", "0")]
    public void AddPostAgent_WhenSettingIsInvalid_StopsWithItsName(string setting, string value)
    {
        // Arrange
        using var provider = Build(s => s[setting] = value);

        // Act
        var error = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<AgentOptions>>().Value);

        // Assert
        Assert.Contains(setting, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddPostAgent_WhenHostNameIsSetByPlatform_UsesItForMiniApp()
    {
        // Arrange
        using var provider = Build(s => s["WEBSITE_HOSTNAME"] = "func-signal.azurewebsites.net");

        // Act
        var options = provider.GetRequiredService<IOptions<AgentOptions>>().Value;

        // Assert
        Assert.Equal("func-signal.azurewebsites.net", options.WebsiteHostName);
    }

    [Fact]
    public void AddPostAgent_WhenBuilt_CreatesEveryFunction()
    {
        // Arrange
        using var provider = Build();
        using var scope = provider.CreateScope();
        Type[] functions =
        [
            typeof(CollectorFunction), typeof(DeduplicationFunction), typeof(ScorerFunction), typeof(AlertSenderFunction),
            typeof(FollowTopicFunction), typeof(DigestFunction), typeof(CleanupFunction), typeof(DailySummaryFunction),
            typeof(TelegramWebhookFunction), typeof(RunNowFunction), typeof(ChatFunction), typeof(PostAgent.Chat.Infrastructure.ChatQueue),
            typeof(LoginFunction), typeof(LoginPageFunction), typeof(PostAgent.Login.Infrastructure.LoginQueue),
        ];

        // Act
        var created = functions.Select(t => ActivatorUtilities.CreateInstance(scope.ServiceProvider, t)).ToList();

        // Assert
        Assert.All(created, Assert.NotNull);
    }

    [Fact]
    public void AddPostAgent_WhenSessionKeyIsNotSetForLocalStorage_KeepsSessionUnencrypted()
    {
        // Arrange
        using var provider = Build();

        // Act
        var cipher = provider.GetRequiredService<ISessionCipher>();

        // Assert
        Assert.IsType<UnencryptedLocalCipher>(cipher);
    }

    [Fact]
    public void AddPostAgent_WhenSessionKeyIsSet_EncryptsSessionWithKeyVaultKey()
    {
        // Arrange
        using var provider = Build(s => s["SessionKeyId"] = "https://kv-signal.vault.azure.net/keys/tg-session");

        // Act
        var cipher = provider.GetRequiredService<ISessionCipher>();

        // Assert
        Assert.IsType<EnvelopeCipher>(cipher);
    }

    [Fact]
    public void AddPostAgent_WhenStorageIsInAzureWithoutSessionKey_RefusesToStart()
    {
        // Act
        var error = Assert.Throws<InvalidOperationException>(() => Build(s =>
        {
            s.Remove("AzureWebJobsStorage");
            s["AzureWebJobsStorage:accountName"] = "stsignal";
        }));

        // Assert
        Assert.Contains("SessionKeyId", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddPostAgent_WhenBuilt_GivesChatItsOwnModelClientNextToScoringOne()
    {
        // Arrange
        using var provider = Build();

        // Act
        var scoring = provider.GetRequiredService<IChatClient>();
        var chat = provider.GetRequiredKeyedService<IChatClient>(AiServices.ChatClientKey);

        // Assert
        Assert.NotSame(scoring, chat);
        Assert.NotNull(scoring.GetService<UsageRecordingChatClient>());
        Assert.NotNull(chat.GetService<UsageRecordingChatClient>());
        Assert.Equal("gpt-5.4-nano", scoring.GetService<ChatClientMetadata>()?.DefaultModelId);
        Assert.Equal("gpt-6.1-terra", chat.GetService<ChatClientMetadata>()?.DefaultModelId);
    }

    [Fact]
    public void AddPostAgent_WhenChatModelIsSet_BuildsChatClientForIt()
    {
        // Arrange
        using var provider = Build(s => s["OpenAIChatModel"] = "gpt-6.1-sol");

        // Act
        var chat = provider.GetRequiredKeyedService<IChatClient>(AiServices.ChatClientKey);

        // Assert
        Assert.Equal("gpt-6.1-sol", chat.GetService<ChatClientMetadata>()?.DefaultModelId);
    }

    [Fact]
    public void AddPostAgent_WhenBuilt_KeysChatQueueAndLeavesScoringQueueUnkeyed()
    {
        // Arrange
        using var provider = Build();

        // Act
        var scoring = provider.GetRequiredService<QueueClient>();
        var chat = provider.GetRequiredKeyedService<QueueClient>(StorageNames.ChatQueue);

        // Assert
        Assert.Equal((StorageNames.ScoringQueue, StorageNames.ChatQueue), (scoring.Name, chat.Name));
    }

    [Fact]
    public void AddPostAgent_WhenBuilt_CreatesChatAgentInScope()
    {
        // Arrange (scoped: its Telegram client is a typed HttpClient, which must not live as long as the process)
        using var provider = Build();
        using var scope = provider.CreateScope();

        // Act
        var agent = scope.ServiceProvider.GetRequiredService<IChatAgent>();

        // Assert
        Assert.NotNull(agent);
    }

    [Fact]
    public void AddPostAgent_WhenBuilt_AsksPairingBeforeEveryOtherMessageHandler()
    {
        // Arrange (pairing claims every /start, so no other handler may see one first)
        using var provider = Build();
        using var scope = provider.CreateScope();

        // Act
        var handlers = scope.ServiceProvider.GetServices<IIncomingMessageHandler>().ToList();

        // Assert
        Assert.True(handlers.Count > 1);
        Assert.IsType<PairingInbox>(handlers[0]);
    }

    [Fact]
    public void AddPostAgent_WhenBuilt_RegistersEveryTimerJobUnderUniqueName()
    {
        // Arrange
        using var provider = Build();
        using var scope = provider.CreateScope();

        // Act
        var names = scope.ServiceProvider.GetServices<IJob>().Select(j => j.Name).Order().ToList();

        // Assert
        Assert.Equal(["collect", "daily-summary", "digest"], names);
    }

    [Fact]
    public void AddPostAgent_WhenBuilt_RunsEveryCleanupTask()
    {
        // Arrange
        using var provider = Build();

        // Act
        var tasks = provider.GetServices<ICleanupTask>().Select(t => t.GetType()).ToList();

        // Assert
        Assert.Contains(typeof(PostsCleanup), tasks);
        Assert.Contains(typeof(ChatStateCleanup), tasks);
        Assert.Contains(typeof(OldDailySummariesCleanup), tasks);
    }

    [Fact]
    public void AddPostAgent_RunNowCommandLine_KnowsEveryJobAndQueueName()
    {
        // Arrange
        using var provider = Build();
        using var scope = provider.CreateScope();
        var tool = RepositoryFile("tools", "run-now.cs");

        // Act
        var jobsLine = tool.Split('\n').Single(l => l.StartsWith("string[] jobs = ", StringComparison.Ordinal));

        // Assert
        Assert.Contains($"const string queueName = \"{StorageNames.RunNowQueue}\";", tool, StringComparison.Ordinal);
        Assert.All(scope.ServiceProvider.GetServices<IJob>(), job => Assert.Contains($"\"{job.Name}\"", jobsLine, StringComparison.Ordinal));
    }

    [Fact]
    public void AddPostAgent_LocalSettingsExample_HasOnlySettingsTheCodeKnows()
    {
        // Arrange
        using var json = JsonDocument.Parse(RepositoryFile("src", "PostAgent.Functions", "local.settings.json.example"));
        var known = typeof(AgentOptions).GetProperties().Select(p => p.Name).Concat(["AzureWebJobsStorage", "FUNCTIONS_WORKER_RUNTIME"]).ToHashSet();

        // Act
        var unknown = json.RootElement.GetProperty("Values").EnumerateObject()
            .Select(p => p.Name)
            .Where(name => !known.Contains(name) && !name.EndsWith("Schedule", StringComparison.Ordinal))
            .ToList();

        // Assert
        Assert.Empty(unknown);
    }
}
