using PostAgent.Alerts;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Alerts;

public sealed class AlertSelectorTests
{
    private static AgentOptions Options(Action<AgentOptions>? configure = null) =>
        OptionsFactory.Default(o =>
        {
            o.AlertSources = "chat";
            configure?.Invoke(o);
        });

    private static IReadOnlyList<string> SelectGroup(PostEntity[] candidates, PostEntity[] recent, AgentOptions? options = null) =>
        AlertSelector.SelectGroup(candidates, recent, options ?? Options(), TestClock.Now).Select(p => p.RowKey).ToList();

    [Fact]
    public void SelectGroup_WhenScoreReachesThreshold_ChoosesPost()
    {
        // Act
        var chosen = SelectGroup([PostFactory.FromGroup("a", score: 9)], []);

        // Assert
        Assert.Equal(["a"], chosen);
    }

    [Fact]
    public void SelectGroup_WhenScoreIsBelowThresholdAndBundleIsSmall_ChoosesNothing()
    {
        // Act
        var chosen = SelectGroup([PostFactory.FromGroup("a", score: 8, messages: 7)], []);

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenBundleIsLarge_ChoosesPostWhateverItsScore()
    {
        // Act
        var chosen = SelectGroup([PostFactory.FromGroup("a", score: 2, messages: 8)], []);

        // Assert
        Assert.Equal(["a"], chosen);
    }

    [Fact]
    public void SelectGroup_WhenPostIsFromChannel_ChoosesNothing()
    {
        // Arrange
        var channelPost = PostFactory.Scored("a", score: 10, source: "chat");

        // Act
        var chosen = SelectGroup([channelPost], []);

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenGroupIsNotInAlertSources_ChoosesNothing()
    {
        // Act
        var chosen = SelectGroup([PostFactory.FromGroup("a", score: 10, source: "other")], []);

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenPostIsOlderThanWindowOrAlreadySent_ChoosesNothing()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.FromGroup("old", score: 10, hoursAgo: 5), PostFactory.FromGroup("sent", score: 10, status: PostStatus.Sent)];

        // Act
        var chosen = SelectGroup(posts, posts, Options(o => o.AlertWindowHours = 3));

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenGroupIsInCooldown_ChoosesNothing()
    {
        // Arrange
        PostEntity[] posts =
        [
            PostFactory.FromGroup("earlier", status: PostStatus.Sent, alertedAt: TestClock.Now.AddHours(-1)),
            PostFactory.FromGroup("new", score: 10),
        ];

        // Act
        var chosen = SelectGroup(posts, posts, Options(o => o.AlertCooldownHours = 3));

        // Assert
        Assert.Empty(chosen);
    }

    [Fact]
    public void SelectGroup_WhenCooldownIsOver_ChoosesNewPost()
    {
        // Arrange
        PostEntity[] posts =
        [
            PostFactory.FromGroup("earlier", hoursAgo: 5, status: PostStatus.Sent, alertedAt: TestClock.Now.AddHours(-4)),
            PostFactory.FromGroup("new", score: 10),
        ];

        // Act
        var chosen = SelectGroup(posts, posts, Options(o => o.AlertCooldownHours = 3));

        // Assert
        Assert.Equal(["new"], chosen);
    }

    [Fact]
    public void SelectGroup_WhenGroupHasSeveralPosts_ChoosesItsBestOnly()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.FromGroup("a", score: 9), PostFactory.FromGroup("b", score: 10)];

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
            PostFactory.FromGroup("a", score: 9, source: "g1"),
            PostFactory.FromGroup("b", score: 10, source: "g2"),
            PostFactory.FromGroup("c", score: 9, messages: 12, source: "g3"),
            PostFactory.FromGroup("d", score: 9, source: "g4"),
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
        var decided = PostFactory.FromGroup("a", score: 10);
        decided.WatchAlertedAt = TestClock.Now.AddMinutes(-5);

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
            .Select(i => PostFactory.Scored("w" + i, score: i, source: "s" + i, text: "Google core update is out"))
            .ToList();

        // Act
        var hits = AlertSelector.SelectWatched(posts, ["google core update"], new Dictionary<string, float[]>(), Options(), TestClock.Now);

        // Assert
        Assert.Equal(["w9", "w8", "w7", "w6", "w5"], hits.Select(h => h.Post.RowKey));
    }
}
