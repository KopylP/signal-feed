using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Collecting;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;
using PostAgent.Tests.Fakes;
using static PostAgent.Tests.TestData;

namespace PostAgent.Tests.Collecting;

public class CollectorJobTests
{
    private readonly InMemoryPostRepository _repo = new();
    private FakePostQueue _queue = new();
    private readonly RecordingNotifier _notifier = new();
    private readonly FakeSessionLock _lock = new();
    private readonly ImmediateTimeProvider _time = new();
    private FakeSourceReaderFactory? _readers;
    private FakeSourceThrottles _throttles = new();
    private FakeEffectiveOptions _effective = new(new AgentOptions());

    private InMemoryOverridesStore Overrides { get; } = new();

    private CollectorJob CreateJob(string sources, FakeSourceReader reader, FakeSourceCursors cursors)
    {
        var app = new AgentOptions { Sources = sources, ScoringBatchSize = 2 };
        _effective = new FakeEffectiveOptions(app);
        var options = Microsoft.Extensions.Options.Options.Create(app);
        var editor = new SettingsEditor(Overrides, options, _effective, new OverridesChanges(options, DefaultPrompts.Library), new FakeTopicsToFollowQueue(), NullLogger<SettingsEditor>.Instance);
        var collector = new SourceCollector(_repo, cursors, _queue, editor, NullLogger<SourceCollector>.Instance);
        _readers = new FakeSourceReaderFactory(reader);
        return new(_readers, collector, _lock, _notifier, _effective, editor, cursors, _throttles, _time, NullLogger<CollectorJob>.Instance);
    }

    private static Func<int, SourceBatch> Channel(string username, params int[] ids) =>
        _ => new SourceBatch(new SourceInfo(username, SourceType.Channel), ids.Select(i => Message(i)).ToList(), ids.Max());

    [Fact]
    public async Task Takes_one_snapshot_of_the_effective_options_for_all_sources()
    {
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 1), ["tech"] = Channel("tech", 1) });

        await CreateJob("news,tech", reader, new FakeSourceCursors()).RunAsync(CancellationToken.None);

        Assert.Equal(1, _effective.Reads);
        Assert.Equal(2, reader.Reads.Count);
    }

    [Fact]
    public async Task Skips_the_run_while_another_collection_holds_the_telegram_session()
    {
        _lock.Busy = true;
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 1) });
        var cursors = new FakeSourceCursors();

        await CreateJob("news", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Equal(0, _readers?.Opened);
        Assert.Empty(cursors.Values);
        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task Closes_the_telegram_reader_before_the_session_lock_is_released()
    {
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 1) });
        bool? closedAtRelease = null;
        _lock.OnRelease = () => closedAtRelease = reader.Disposed;

        await CreateJob("news", reader, new FakeSourceCursors()).RunAsync(CancellationToken.None);

        Assert.True(closedAtRelease);
    }

    [Fact]
    public async Task Pauses_between_sources_through_the_time_provider()
    {
        var reader = new FakeSourceReader(new() { ["a"] = Channel("a", 1), ["b"] = Channel("b", 1), ["c"] = Channel("c", 1) });

        await CreateJob("a,b,c", reader, new FakeSourceCursors()).RunAsync(CancellationToken.None);

        Assert.Equal(2, _time.Delays);
    }

    [Fact]
    public async Task Releases_the_session_lock_after_the_run()
    {
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 1) });

        await CreateJob("news", reader, new FakeSourceCursors()).RunAsync(CancellationToken.None);

        Assert.Equal(1, _lock.Acquired);
        Assert.Equal(1, _lock.Released);
    }

    [Fact]
    public async Task Stores_the_posts_queues_them_for_scoring_and_advances_the_cursor()
    {
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 1, 2, 3) });
        var cursors = new FakeSourceCursors(new() { ["news"] = 0 });

        await CreateJob("news", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Equal(["news_1", "news_2", "news_3"], _repo.Added.Select(p => p.RowKey));
        Assert.Equal(_repo.Added.Select(p => p.ToRef()), _queue.Enqueued);
        Assert.Equal(2, _queue.BatchSize);
        Assert.Equal(3, cursors.Values["news"]);
        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task Reads_from_the_saved_cursor()
    {
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 8) });
        var cursors = new FakeSourceCursors(new() { ["news"] = 7 });

        await CreateJob("news", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Equal([("news", 7)], reader.Reads);
    }

    [Fact]
    public async Task A_failing_source_does_not_stop_the_others_and_is_reported()
    {
        var reader = new FakeSourceReader(new()
        {
            ["bad"] = _ => throw new InvalidOperationException("boom"),
            ["good"] = Channel("good", 1),
        });
        var cursors = new FakeSourceCursors();

        await CreateJob("bad,good", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Equal(1, cursors.Values["good"]);
        Assert.DoesNotContain("bad", cursors.Values.Keys);
        var report = Assert.Single(_notifier.Sent);
        Assert.Contains("@bad: boom", report);
    }

    [Fact]
    public async Task A_throttled_source_is_skipped_quietly_until_the_next_run()
    {
        var reader = new FakeSourceReader(new()
        {
            ["slow"] = _ => throw new SourceThrottledException("FLOOD_WAIT_300", new InvalidOperationException()),
        });
        var cursors = new FakeSourceCursors();

        await CreateJob("slow", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Empty(cursors.Values);
        Assert.Empty(_notifier.Sent);
        Assert.Equal(1, _throttles.Runs["slow"]);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(CollectorJob.ReportAfterThrottledRuns - 1, true)]
    [InlineData(CollectorJob.ReportAfterThrottledRuns, false)]
    public async Task Reports_a_throttled_source_once_when_it_was_throttled_several_runs_in_a_row(int runsBefore, bool reported)
    {
        _throttles = new FakeSourceThrottles(new() { ["slow"] = runsBefore });
        var reader = new FakeSourceReader(new()
        {
            ["slow"] = _ => throw new SourceThrottledException("FLOOD_WAIT_7200", new InvalidOperationException()),
        });

        await CreateJob("slow", reader, new FakeSourceCursors()).RunAsync(CancellationToken.None);

        if (reported)
        {
            Assert.Contains("@slow: Telegram тимчасово обмежив запити (FLOOD_WAIT_7200)", Assert.Single(_notifier.Sent));
        }
        else
        {
            Assert.Empty(_notifier.Sent);
        }
    }

    [Fact]
    public async Task A_failed_throttle_count_still_skips_the_source_quietly()
    {
        _throttles = new FakeSourceThrottles { Failure = new InvalidOperationException("storage is down") };
        var reader = new FakeSourceReader(new()
        {
            ["slow"] = _ => throw new SourceThrottledException("FLOOD_WAIT_300", new InvalidOperationException()),
            ["news"] = Channel("news", 1),
        });
        var cursors = new FakeSourceCursors();

        await CreateJob("slow,news", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Empty(_notifier.Sent);
        Assert.Equal(1, cursors.Values["news"]);
    }

    [Fact]
    public async Task Does_not_move_the_cursor_when_queueing_fails_so_the_next_run_reads_the_same_messages()
    {
        _queue = new FakePostQueue { Failure = new InvalidOperationException("queue down") };
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 1, 2) });
        var cursors = new FakeSourceCursors(new() { ["news"] = 0 });

        await CreateJob("news", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Equal(0, cursors.Values["news"]);
        Assert.Contains("@news: queue down", Assert.Single(_notifier.Sent));
    }

    [Fact]
    public async Task Queues_the_posts_of_all_sources_in_one_write_after_reading_them()
    {
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 1), ["tech"] = Channel("tech", 5, 6) });
        var cursors = new FakeSourceCursors();

        await CreateJob("news,tech", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Equal(1, _queue.Writes);
        Assert.Equal(["news_1", "tech_5", "tech_6"], _queue.Enqueued.Select(r => r.RowKey));
        Assert.Equal(1, cursors.Values["news"]);
        Assert.Equal(6, cursors.Values["tech"]);
    }

    [Fact]
    public async Task A_failed_queue_write_leaves_the_cursors_of_every_source_and_reports_each()
    {
        _queue = new FakePostQueue { Failure = new InvalidOperationException("queue down") };
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 1), ["tech"] = Channel("tech", 5) });
        var cursors = new FakeSourceCursors(new() { ["news"] = 0, ["tech"] = 4 });

        await CreateJob("news,tech", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Equal(0, cursors.Values["news"]);
        Assert.Equal(4, cursors.Values["tech"]);
        var report = Assert.Single(_notifier.Sent);
        Assert.Contains("@news: queue down", report);
        Assert.Contains("@tech: queue down", report);
    }

    private static Func<int, SourceBatch> Quiet(string username, int lastPostId) =>
        _ => new SourceBatch(new SourceInfo(username, SourceType.Channel), [], lastPostId);

    [Fact]
    public async Task Marks_a_source_verified_after_a_read_with_no_new_posts()
    {
        Overrides.Seed(SettingsOverrides.Empty with { Sources = [new SourceEntry("fresh", false)] });
        var reader = new FakeSourceReader(new() { ["fresh"] = Quiet("fresh", 5) });

        await CreateJob("fresh", reader, new FakeSourceCursors()).RunAsync(CancellationToken.None);

        Assert.True(Assert.Single(Overrides.Current!.Sources!).Verified);
    }

    [Fact]
    public async Task Does_not_mark_a_source_whose_read_failed()
    {
        Overrides.Seed(SettingsOverrides.Empty with { Sources = [new SourceEntry("fresh", false)] });
        var reader = new FakeSourceReader(new() { ["fresh"] = _ => throw new InvalidOperationException("no such channel") });

        await CreateJob("fresh", reader, new FakeSourceCursors()).RunAsync(CancellationToken.None);

        Assert.False(Assert.Single(Overrides.Current!.Sources!).Verified);
    }

    [Fact]
    public async Task A_failed_mark_does_not_fail_the_collection()
    {
        Overrides.Seed(SettingsOverrides.Empty with { Sources = [new SourceEntry("fresh", false)] });
        Overrides.BeforeSave = () => throw new InvalidOperationException("blob is down");
        var reader = new FakeSourceReader(new() { ["fresh"] = Channel("fresh", 1) });
        var cursors = new FakeSourceCursors();

        await CreateJob("fresh", reader, cursors).RunAsync(CancellationToken.None);

        Assert.Equal(1, cursors.Values["fresh"]);
        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task Deletes_cursors_of_sources_that_are_no_longer_listed()
    {
        var reader = new FakeSourceReader(new() { ["news"] = Channel("news", 2) });
        var cursors = new FakeSourceCursors(new() { ["news"] = 1, ["removed"] = 9 });

        await CreateJob("news", reader, cursors).RunAsync(CancellationToken.None);

        Assert.DoesNotContain("removed", cursors.Values.Keys);
        Assert.Equal(2, cursors.Values["news"]);
    }

    [Fact]
    public async Task The_failure_message_offers_removal_only_for_unverified_sources()
    {
        Overrides.Seed(SettingsOverrides.Empty with { Sources = [new SourceEntry("old", true), new SourceEntry("fresh", false)] });
        var reader = new FakeSourceReader(new()
        {
            ["old"] = _ => throw new InvalidOperationException("boom"),
            ["fresh"] = _ => throw new InvalidOperationException("boom"),
        });

        await CreateJob("old,fresh", reader, new FakeSourceCursors()).RunAsync(CancellationToken.None);

        Assert.Equal(["sd:fresh"], MenuCallbacksData(Assert.Single(_notifier.Keyboards)));
    }

    private static IEnumerable<string> MenuCallbacksData(PostAgent.Shared.Notifications.InlineKeyboard keyboard) =>
        keyboard.Rows.SelectMany(r => r).Select(b => b.Data);
}
