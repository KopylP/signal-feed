using PostAgent.Digest;
using PostAgent.Shared.Posts;
using static PostAgent.Tests.TestData;

namespace PostAgent.Tests.Digest;

public sealed class DigestSelectorTests
{
    [Fact]
    public void Normal_day_takes_best_posts_sorted_by_score_then_newer_first()
    {
        var posts = new[]
        {
            Post("a", score: 9, hoursAgo: 5),
            Post("b", score: 8, hoursAgo: 4),
            Post("c", score: 8, hoursAgo: 2),
            Post("d", score: 7, hoursAgo: 3),
            Post("e", score: 3, hoursAgo: 1),
        };

        var items = DigestSelector.Build(posts, Options(o => o.DigestSize = 3), Now);

        Assert.Equal(["a", "c", "b"], items.Select(i => i.Post.RowKey));
        Assert.All(items, i => Assert.True(i.IsInteresting));
    }

    [Fact]
    public void Day_without_posts_above_threshold_still_returns_the_best_marked_as_not_interesting()
    {
        var posts = new[] { Post("a", score: 5), Post("b", score: 6) };

        var items = DigestSelector.Build(posts, Options(o => o.InterestingThreshold = 7), Now);

        Assert.Equal(["b", "a"], items.Select(i => i.Post.RowKey));
        Assert.All(items, i => Assert.False(i.IsInteresting));
    }

    [Fact]
    public void Score_equal_to_threshold_is_interesting()
    {
        var items = DigestSelector.Build([Post("a", score: 7)], Options(o => o.InterestingThreshold = 7), Now);
        Assert.True(items[0].IsInteresting);
    }

    [Fact]
    public void Day_without_any_posts_gives_empty_digest()
    {
        Assert.Empty(DigestSelector.Build([], Options(), Now));
    }

    [Fact]
    public void Duplicates_are_dropped()
    {
        var posts = new[] { Post("a", score: 9), Post("b", score: 4, duplicateOf: "a") };

        var items = DigestSelector.Build(posts, Options(), Now);

        Assert.Equal(["a"], items.Select(i => i.Post.RowKey));
    }

    [Fact]
    public void Falls_back_to_48_hours_when_nothing_in_the_last_26_hours()
    {
        var posts = new[] { Post("old", score: 8, hoursAgo: 30), Post("older", score: 8, hoursAgo: 60) };

        var items = DigestSelector.Build(posts, Options(), Now);

        Assert.Equal(["old"], items.Select(i => i.Post.RowKey));
    }

    [Fact]
    public void Does_not_use_48_hours_when_there_are_posts_in_the_last_24()
    {
        var posts = new[] { Post("fresh", score: 2, hoursAgo: 2), Post("old", score: 9, hoursAgo: 30) };

        var items = DigestSelector.Build(posts, Options(), Now);

        Assert.Equal(["fresh"], items.Select(i => i.Post.RowKey));
    }

    [Fact]
    public void Ignores_posts_that_are_not_scored()
    {
        var posts = new[]
        {
            Post("new", status: PostStatus.New, score: null),
            Post("sent", status: PostStatus.Sent, score: 9),
            Post("ok", score: 5),
        };

        var items = DigestSelector.Build(posts, Options(), Now);

        Assert.Equal(["ok"], items.Select(i => i.Post.RowKey));
    }
    [Fact]
    public void Counts_the_posts_that_did_not_make_it_into_the_digest_by_reason()
    {
        var posts = new[]
        {
            Post("top", score: 9),
            Post("copy", score: 4, duplicateOf: "top"),
            Post("weak1", score: 2),
            Post("weak2", score: 1),
            Post("sent", status: PostStatus.Sent, score: 8),
        };
        var items = DigestSelector.Build(posts, Options(o => o.DigestSize = 1), Now);

        var skipped = DigestSelector.CountSkipped(posts, items, Now);

        Assert.Equal(new DigestSkipped(Duplicates: 1, Other: 2), skipped);
    }

    [Fact]
    public void A_near_duplicate_that_the_embedding_stage_kept_from_scoring_is_counted_as_skipped()
    {
        var posts = new[] { Post("a", score: 9), Post("copy", score: null, duplicateOf: "a") };
        var items = DigestSelector.Build(posts, Options(), Now);

        Assert.Equal(new DigestSkipped(Duplicates: 1, Other: 0), DigestSelector.CountSkipped(posts, items, Now));
    }

    [Fact]
    public void Nothing_is_skipped_when_every_candidate_is_in_the_digest()
    {
        var posts = new[] { Post("a", score: 9), Post("b", score: 8) };
        var items = DigestSelector.Build(posts, Options(), Now);

        Assert.Equal(DigestSkipped.None, DigestSelector.CountSkipped(posts, items, Now));
    }

    [Fact]
    public void Post_published_just_before_the_previous_digest_is_not_missed()
    {
        var posts = new[] { Post("fresh", score: 2, hoursAgo: 2), Post("late", score: 9, hoursAgo: 25) };

        var items = DigestSelector.Build(posts, Options(), Now);

        Assert.Equal(["late", "fresh"], items.Select(i => i.Post.RowKey));
    }

    [Fact]
    public void Counts_as_unscored_only_new_posts_past_the_scoring_grace_and_inside_the_digest_window()
    {
        var posts = new[]
        {
            Post("stuck", score: null, hoursAgo: 3, status: PostStatus.New),
            Post("just_collected", score: null, hoursAgo: 1, status: PostStatus.New),
            Post("before_last_digest", score: null, hoursAgo: 30, status: PostStatus.New),
            Post("scored", score: 5, hoursAgo: 3),
        };

        Assert.Equal(1, DigestSelector.CountUnscored(posts, Now));
    }
}
