namespace PostAgent.Shared.Queues;

// A queue whose poison queue holds messages: the Functions host moved them there after maxDequeueCount failed tries (host.json).
public sealed record PoisonQueueCount(string Queue, int Messages);
