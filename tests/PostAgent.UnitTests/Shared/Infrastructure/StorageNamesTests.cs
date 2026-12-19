using System.Reflection;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.UnitTests.Shared.Infrastructure;

public sealed class StorageNamesTests
{
    [Fact]
    public void TriggerQueues_ComparedWithFunctions_ListsEveryQueueAFunctionIsTriggeredBy()
    {
        // Every trigger queue is watched for poison messages, so a new one must not be forgotten.
        // Act
        var triggered = typeof(PostAgent.Chat.ChatFunction).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods())
            .SelectMany(m => m.GetParameters())
            .SelectMany(p => p.GetCustomAttributes())
            .Where(a => a.GetType().FullName == "Microsoft.Azure.Functions.Worker.QueueTriggerAttribute")
            .Select(a => (string?)a.GetType().GetProperty("QueueName")?.GetValue(a))
            .ToHashSet();

        // Assert
        Assert.NotEmpty(triggered);
        Assert.Equal(triggered.Order(), StorageNames.TriggerQueues.Order()!);
    }
}
