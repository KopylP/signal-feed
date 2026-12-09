using System.Reflection;
using PostAgent.Shared.Infrastructure;

namespace PostAgent.Tests.Shared.Infrastructure;

public sealed class TriggerQueuesTests
{
    [Fact]
    public void Every_queue_a_function_is_triggered_by_is_watched_for_poison_messages()
    {
        var host = typeof(PostAgent.Chat.ChatFunction).Assembly;
        var triggered = host.GetTypes()
            .SelectMany(t => t.GetMethods())
            .SelectMany(m => m.GetParameters())
            .SelectMany(p => p.GetCustomAttributes())
            .Where(a => a.GetType().FullName == "Microsoft.Azure.Functions.Worker.QueueTriggerAttribute")
            .Select(a => (string?)a.GetType().GetProperty("QueueName")?.GetValue(a))
            .ToHashSet();

        Assert.NotEmpty(triggered);
        Assert.Equal(triggered.Order(), StorageNames.TriggerQueues.Order()!);
    }
}
