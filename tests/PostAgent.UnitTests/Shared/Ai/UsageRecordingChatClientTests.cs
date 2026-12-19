using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Stats;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Ai;

public sealed class UsageRecordingChatClientTests
{
    private static readonly ChatMessage[] Question = [new(ChatRole.User, "q")];
    private static readonly DateOnly Today = DateOnly.FromDateTime(TestClock.Now.UtcDateTime);

    private readonly Mock<IChatClient> _inner = new();
    private readonly Mock<IUsageStore> _store = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private UsageRecordingChatClient Client() =>
        new(_inner.Object, _store.Object, new FakeTimeProvider(TestClock.Now), "chat", NullLogger<UsageRecordingChatClient>.Instance);

    private static UsageDetails Usage(long input, long output) => new() { InputTokenCount = input, OutputTokenCount = output };

    [Fact]
    public async Task GetResponseAsync_WhenResponseReportsUsage_RecordsItForTodayAndPurpose()
    {
        // Arrange
        _inner.SetupReply(Usage(100, 20));

        // Act
        await Client().GetResponseAsync(Question, cancellationToken: Ct);

        // Assert
        _store.Verify(s => s.RecordAsync(Today, "chat", 100, 20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetResponseAsync_WhenResponseReportsNoUsage_RecordsNothing()
    {
        // Arrange
        _inner.SetupReply(usage: null);

        // Act
        await Client().GetResponseAsync(Question, cancellationToken: Ct);

        // Assert
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetResponseAsync_WhenCallerIsCancelled_RecordsWithItsOwnToken()
    {
        // Arrange
        _inner.SetupReply(Usage(5, 5));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        // Act
        var response = await Client().GetResponseAsync(Question, cancellationToken: cancelled.Token);

        // Assert
        Assert.Equal("ok", response.Text);
        _store.Verify(s => s.RecordAsync(Today, "chat", 5, 5, It.Is<CancellationToken>(t => !t.IsCancellationRequested)), Times.Once);
    }

    [Fact]
    public async Task GetResponseAsync_WhenStoreFails_ReturnsResponse()
    {
        // Arrange
        _inner.SetupReply(Usage(1, 1));
        _store.Setup(s => s.RecordAsync(It.IsAny<DateOnly>(), It.IsAny<string>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("storage down"));

        // Act
        var response = await Client().GetResponseAsync(Question, cancellationToken: Ct);

        // Assert
        Assert.Equal("ok", response.Text);
    }

    [Fact]
    public async Task GetStreamingResponseAsync_WhenStreamReportsUsageInParts_RecordsTheirSumOnceAtEnd()
    {
        // Arrange
        _inner.SetupStream(ChatClientMock.UsageUpdate(40, 5), new ChatResponseUpdate(ChatRole.Assistant, "ok"), ChatClientMock.UsageUpdate(60, 15));

        // Act
        await Client().GetStreamingResponseAsync(Question, cancellationToken: Ct).ToListAsync(Ct);

        // Assert
        _store.Verify(s => s.RecordAsync(Today, "chat", 100, 20, It.IsAny<CancellationToken>()), Times.Once);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetStreamingResponseAsync_WhenConsumerStopsEarly_RecordsWhatWasStreamed()
    {
        // Arrange
        _inner.SetupStream(ChatClientMock.UsageUpdate(100, 20), new ChatResponseUpdate(ChatRole.Assistant, "ok"));

        // Act
        await foreach (var _ in Client().GetStreamingResponseAsync(Question, cancellationToken: Ct))
        {
            break;
        }

        // Assert
        _store.Verify(s => s.RecordAsync(Today, "chat", 100, 20, It.IsAny<CancellationToken>()), Times.Once);
    }
}
