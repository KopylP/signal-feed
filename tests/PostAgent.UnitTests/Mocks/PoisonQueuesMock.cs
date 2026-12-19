using PostAgent.Shared.Queues;

namespace PostAgent.UnitTests.Mocks;

public static class PoisonQueuesMock
{
    public static void SetupCounts(this Mock<IPoisonQueues> queues, params PoisonQueueCount[] counts) =>
        queues.Setup(q => q.CountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(counts);

    public static void SetupFailure(this Mock<IPoisonQueues> queues, Exception failure) =>
        queues.Setup(q => q.CountAsync(It.IsAny<CancellationToken>())).ThrowsAsync(failure);
}
