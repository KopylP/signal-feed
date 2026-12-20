using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Chat.Agent;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Chat.Agent;

public sealed class ChatDraftStreamTests
{
    private static readonly long Owner = TestChats.Owner;
    private static readonly long DraftId = Any.Of<long>();

    private readonly Mock<IChatDrafts> _drafts = new();
    private readonly FakeTimeProvider _time = new(TestClock.Now);

    private ChatDraftStream Create() => new(_drafts.Object, _time, NullLogger<ChatDraftStream>.Instance, Owner, DraftId);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Any gap shorter than the spacing between two drafts.
    private static TimeSpan TooSoon() => TimeSpan.FromMilliseconds(Any.Int(1, (int)ChatDraftStream.MinInterval.TotalMilliseconds - 1));

    // A started stream whose spacing window has passed.
    private async Task<ChatDraftStream> StartedAsync()
    {
        var stream = Create();
        await stream.StartAsync(Ct);
        _time.Advance(ChatDraftStream.MinInterval);
        return stream;
    }

    // The keep-alive runs on its own task, so the test waits for what it does.
    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10, Ct);
        }
    }

    [Fact]
    public async Task StartAsync_WhenCalled_SendsThinkingPlaceholder()
    {
        // Act
        await Create().StartAsync(Ct);

        // Assert
        Assert.Equal([(Owner, DraftId, ChatDraftStream.Placeholder)], _drafts.Sent());
    }

    [Fact]
    public async Task OnTextAsync_WhenTextGrows_SendsItUnderSameDraftId()
    {
        // Arrange
        var stream = await StartedAsync();
        await stream.OnTextAsync("Перша частина тексту", Ct);
        _time.Advance(ChatDraftStream.MinInterval);

        // Act
        await stream.OnTextAsync("Перша частина тексту і друга", Ct);

        // Assert
        Assert.Equal([ChatDraftStream.Placeholder, "Перша частина тексту", "Перша частина тексту і друга"], _drafts.SentTexts());
        Assert.All(_drafts.Sent(), s => Assert.Equal((Owner, DraftId), (s.ChatId, s.DraftId)));
    }

    [Fact]
    public async Task OnTextAsync_WhenUpdatesComeTooFast_SkipsThemAndNextCarriesEverything()
    {
        // Arrange
        var stream = Create();
        await stream.StartAsync(Ct);
        await stream.OnTextAsync("a b c", Ct);
        _time.Advance(TooSoon());
        await stream.OnTextAsync("a b c d", Ct);
        _time.Advance(ChatDraftStream.MinInterval);

        // Act
        await stream.OnTextAsync("a b c d e", Ct);

        // Assert
        Assert.Equal([ChatDraftStream.Placeholder, "a b c d e"], _drafts.SentTexts());
    }

    [Fact]
    public async Task OnTextAsync_WhenIntervalPassedSinceLastSend_SendsAgain()
    {
        // Arrange
        var stream = await StartedAsync();
        await stream.OnTextAsync("a b c", Ct);
        _time.Advance(TooSoon());
        await stream.OnTextAsync("a b c d", Ct);
        _time.Advance(ChatDraftStream.MinInterval);

        // Act
        await stream.OnTextAsync("a b c d e", Ct);

        // Assert
        Assert.Equal([ChatDraftStream.Placeholder, "a b c", "a b c d e"], _drafts.SentTexts());
    }

    [Theory]
    [InlineData("Так")]
    [InlineData("Так, це")]
    public async Task OnTextAsync_WhenOneOrTwoWords_KeepsPlaceholder(string text)
    {
        // Arrange
        var stream = await StartedAsync();

        // Act
        await stream.OnTextAsync(text, Ct);

        // Assert
        Assert.Equal([ChatDraftStream.Placeholder], _drafts.SentTexts());
    }

    [Fact]
    public async Task OnTextAsync_WhenThirdWordArrives_ReplacesPlaceholderWithText()
    {
        // Arrange
        var stream = await StartedAsync();

        // Act
        await stream.OnTextAsync("Так, це ось", Ct);

        // Assert
        Assert.Equal([ChatDraftStream.Placeholder, "Так, це ось"], _drafts.SentTexts());
    }

    [Fact]
    public async Task OnTextAsync_WhenTextIsSameOrEmpty_DoesNotSendAgain()
    {
        // Arrange
        var stream = Create();
        _time.Advance(ChatDraftStream.MinInterval);
        await stream.OnTextAsync("a b c", Ct);
        _time.Advance(ChatDraftStream.MinInterval);

        // Act
        await stream.OnTextAsync("a b c", Ct);
        await stream.OnTextAsync(string.Empty, Ct);

        // Assert
        Assert.Equal(["a b c"], _drafts.SentTexts());
    }

    [Fact]
    public async Task OnTextAsync_WhenTextIsOverLimit_ShowsItsEnd()
    {
        // Arrange
        var stream = await StartedAsync();

        // Act
        await stream.OnTextAsync("a b c " + new string('a', 100) + new string('z', ChatDraftStream.MaxChars), Ct);

        // Assert
        Assert.Equal(new string('z', ChatDraftStream.MaxChars), _drafts.SentTexts()[^1]);
    }

    public static TheoryData<Exception> SendFailures => new()
    {
        new IOException("telegram is down"),
        new OperationCanceledException("timeout"), // a client reports its own timeout as a cancellation
    };

    [Theory]
    [MemberData(nameof(SendFailures))]
    public async Task StartAsync_WhenSendFails_EndsStreamWithoutThrowing(Exception failure)
    {
        // Arrange
        _drafts.SetupFirstSendFailure(failure);
        var stream = Create();

        // Act
        await stream.StartAsync(Ct);
        _time.Advance(ChatDraftStream.MinInterval);
        await stream.OnTextAsync("a b c", Ct);

        // Assert
        Assert.Single(_drafts.Sent());
    }

    [Fact]
    public async Task StartAsync_WhenHostIsStopping_DoesNotSwallowCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _drafts.SetupFirstSendFailure(new OperationCanceledException(cts.Token));

        // Act
        var act = () => Create().StartAsync(cts.Token);

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(act);
    }

    [Fact]
    public async Task RunKeepAliveAsync_WhileNothingIsWritten_SendsLastTextAgain()
    {
        // Arrange
        var stream = Create();
        await stream.StartAsync(Ct);
        using var stop = new CancellationTokenSource();

        // Act
        var keepAlive = stream.RunKeepAliveAsync(stop.Token);
        _time.Advance(ChatDraftStream.KeepAliveEvery);
        await WaitForAsync(() => _drafts.Sent().Count >= 2);
        _time.Advance(ChatDraftStream.KeepAliveEvery);
        await WaitForAsync(() => _drafts.Sent().Count >= 3);
        await stop.CancelAsync();
        await keepAlive;

        // Assert
        Assert.Equal(3, _drafts.Sent().Count);
        Assert.All(_drafts.Sent(), s => Assert.Equal((Owner, DraftId, ChatDraftStream.Placeholder), s));
    }

    [Fact]
    public async Task RunKeepAliveAsync_WhenAnswerIsDone_EndsQuietly()
    {
        // Arrange
        var stream = Create();
        await stream.StartAsync(Ct);
        using var stop = new CancellationTokenSource();
        var keepAlive = stream.RunKeepAliveAsync(stop.Token);

        // Act
        await stop.CancelAsync();
        await keepAlive;

        // Assert
        Assert.Single(_drafts.Sent());
    }

    [Fact]
    public async Task RunKeepAliveAsync_WhenPauseIsLong_SendsTextAgainBeforeDraftExpires()
    {
        // Arrange
        var stream = await StartedAsync();
        await stream.OnTextAsync("Зараз гляну в пости", Ct);
        using var stop = new CancellationTokenSource();
        var sentAt = _time.GetUtcNow();

        // Act
        var keepAlive = stream.RunKeepAliveAsync(stop.Token);
        DateTimeOffset? resentAt = null;
        for (var step = 0; step < 6 && resentAt is null; step++)
        {
            _time.Advance(ChatDraftStream.KeepAliveCheckEvery);
            await Task.Delay(30, Ct);
            if (_drafts.Sent().Count >= 3)
            {
                resentAt = _time.GetUtcNow();
            }
        }

        await stop.CancelAsync();
        await keepAlive;

        // Assert
        Assert.NotNull(resentAt);
        Assert.True(resentAt - sentAt < TimeSpan.FromSeconds(30), "the draft must be sent again before it expires");
        Assert.Equal("Зараз гляну в пости", _drafts.SentTexts()[^1]);
    }

    [Fact]
    public async Task RunKeepAliveAsync_WhenTextWaitedInSpacingWindow_SendsItWhenNothingElseArrives()
    {
        // Arrange
        var stream = await StartedAsync();
        await stream.OnTextAsync("Зараз гляну в", Ct);
        _time.Advance(TimeSpan.FromMilliseconds(50));
        await stream.OnTextAsync("Зараз гляну в пости.", Ct);
        using var stop = new CancellationTokenSource();

        // Act
        var keepAlive = stream.RunKeepAliveAsync(stop.Token);
        _time.Advance(ChatDraftStream.KeepAliveCheckEvery);
        await WaitForAsync(() => _drafts.Sent().Count >= 3);
        await stop.CancelAsync();
        await keepAlive;

        // Assert
        Assert.Equal([ChatDraftStream.Placeholder, "Зараз гляну в", "Зараз гляну в пости."], _drafts.SentTexts());
    }
}
