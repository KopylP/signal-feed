using PostAgent.Alerts;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Alerts;

public sealed class AlertSelectorTests
{
    private const int Threshold = 9;
    private const int BurstMinPosts = 8;

    // The group in AlertSources; any name.
    private static readonly string Group = Any.String("group");

    private static AgentOptions Options(Action<AgentOptions>? configure = null) =>
        OptionsFactory.Default(o =>
        {
            o.AlertSources = Group;
            o.AlertThreshold = Threshold;
            o.BurstMinPosts = BurstMinPosts;
            configure?.Invoke(o);
        });

    private static PostEntity FromGroup(string rowKey, int? score = null, int? messages = null, double hoursAgo = 1, PostStatus status = PostStatus.Scored,
        DateTimeOffset? alertedAt = null, string? source = null) =>
        PostFactory.FromGroup(rowKey, score ?? Any.Int(Threshold, 10), hoursAgo, source ?? Group, messages ?? Any.Int(1, BurstMinPosts - 1), status, alertedAt);

    private static IReadOnlyList<string> SelectGroup(PostEntity[] candidates, PostEntity[] recent, AgentOptions? options = null) =>
        AlertSelector.SelectGroup(candidates, recent, options ?? Options(), TestClock.Now).Select(p => p.RowKey).ToList();

    [Fact]
    public void SelectGroup_WhenScoreReachesThreshold_ChoosesPost()
    {
        // Act
        var chosen = SelectGroup([FromGroup("a", score: Any.Int(Threshold, 10))], []);

        // Assert
        Assert.Equal(["a"], chosen);
    }

    [Fact]
    public void SelectGroup_WhenScoreIsBelowThresholdAndBundleIsSmall_ChoosesNothing()
    {
        // Act
        var chosen = SelectGroup([FromGroup("a", score: Any.Int(0, Threshold - 1), messages: Any.Int(1, BurstMinPosts - 1))], []);

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenBundleIsLarge_ChoosesPostWhateverItsScore()
    {
        // Act
        var chosen = SelectGroup([FromGroup("a", score: Any.Int(0, 10), messages: Any.Int(BurstMinPosts, 1000))], []);

        // Assert
        Assert.Equal(["a"], chosen);
    }

    [Fact]
    public void SelectGroup_WhenPostIsFromChannel_ChoosesNothing()
    {
        // Arrange
        var channelPost = PostFactory.Scored("a", score: Any.Int(Threshold, 10), source: Group);

        // Act
        var chosen = SelectGroup([channelPost], []);

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenGroupIsNotInAlertSources_ChoosesNothing()
    {
        // Act
        var chosen = SelectGroup([FromGroup("a", source: Any.String("other"))], []);

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenPostIsOlderThanWindowOrAlreadySent_ChoosesNothing()
    {
        // Arrange
        var window = Any.Int(1, 23);
        PostEntity[] posts = [FromGroup("old", hoursAgo: Any.Double(window + 0.1, 24)), FromGroup("sent", status: PostStatus.Sent)];

        // Act
        var chosen = SelectGroup(posts, posts, Options(o => o.AlertWindowHours = window));

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenGroupIsInCooldown_ChoosesNothing()
    {
        // Arrange
        var cooldown = Any.Int(1, 24);
        PostEntity[] posts =
        [
            FromGroup("earlier", status: PostStatus.Sent, alertedAt: TestClock.Now.AddHours(-Any.Double(0, cooldown))),
            FromGroup("new"),
        ];

        // Act
        var chosen = SelectGroup(posts, posts, Options(o => o.AlertCooldownHours = cooldown));

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenCooldownIsOver_ChoosesNewPost()
    {
        // Arrange
        var cooldown = Any.Int(0, 23);
        PostEntity[] posts =
        [
            FromGroup("earlier", hoursAgo: 25, status: PostStatus.Sent, alertedAt: TestClock.Now.AddHours(-Any.Double(cooldown + 0.1, 24))),
            FromGroup("new"),
        ];

        // Act
        var chosen = SelectGroup(posts, posts, Options(o => o.AlertCooldownHours = cooldown));

        // Assert
        Assert.Equal(["new"], chosen);
    }

    [Fact]
    public void SelectGroup_WhenGroupHasSeveralPosts_ChoosesItsBestOnly()
    {
        // Arrange
        PostEntity[] posts = [FromGroup("a", score: Threshold), FromGroup("b", score: 10)];

        // Act
        var chosen = SelectGroup(posts, posts);

        // Assert
        Assert.Equal(["b"], chosen);
    }

    [Fact]
    public void SelectGroup_WhenMoreGroupsQualifyThanAllowedPerRun_ChoosesBestGroups()
    {
        // Arrange
        PostEntity[] posts =
        [
            FromGroup("a", score: 9, messages: 1, source: "g1"),
            FromGroup("b", score: 10, messages: 1, source: "g2"),
            FromGroup("c", score: 9, messages: 12, source: "g3"),
            FromGroup("d", score: 9, messages: 1, source: "g4"),
        ];
        var options = Options(o =>
        {
            o.AlertSources = "g1,g2,g3,g4";
            o.AlertMaxPerRun = 2;
        });

        // Act
        var chosen = SelectGroup(posts, posts, options);

        // Assert
        Assert.Equal(["b", "c"], chosen);
    }

    [Fact]
    public void SelectGroup_WhenTopicAlertWasAlreadyDecided_ChoosesNothing()
    {
        // Arrange
        var decided = FromGroup("a");
        decided.WatchAlertedAt = TestClock.Now.AddMinutes(-Any.Int(1, 60));

        // Act
        var chosen = SelectGroup([decided], []);

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectWatched_WhenManyPostsMatch_ChoosesAtMostFiveBestFirst()
    {
        // Arrange
        var posts = Enumerable.Range(1, 9)
            .Select(i => PostFactory.Scored("w" + i, score: i, text: "Google core update is out"))
            .ToList();

        // Act
        var hits = AlertSelector.SelectWatched(posts, ["google core update"], new Dictionary<string, float[]>(), Options(), TestClock.Now);

        // Assert
        Assert.Equal(["w9", "w8", "w7", "w6", "w5"], hits.Select(h => h.Post.RowKey));
    }
}
