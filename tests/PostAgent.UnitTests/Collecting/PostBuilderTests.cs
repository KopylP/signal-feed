using PostAgent.Collecting;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;
using PostAgent.TestKit.Collecting;

namespace PostAgent.UnitTests.Collecting;

public sealed class PostBuilderTests
{
    private static readonly SourceInfo Channel = new(Any.String("news"), SourceType.Channel);
    private static readonly SourceInfo Group = new("chat", SourceType.Group);

    [Fact]
    public void Build_WhenMessagesAreServiceEmptyOrShort_SkipsThem()
    {
        // Arrange
        TgMessage[] messages =
        [
            TgMessageFactory.Service(1),
            TgMessageFactory.WithoutText(2),
            TgMessageFactory.Text(3, "   "),
            TgMessageFactory.Text(4, "коротко"),
            TgMessageFactory.Text(5),
        ];

        // Act
        var posts = PostBuilder.Build(Channel, messages, OptionsFactory.Default());

        // Assert
        Assert.Equal($"{Channel.Username}_5", Assert.Single(posts).RowKey);
    }

    [Fact]
    public void Build_WhenMessageIsExactlyMinPostChars_KeepsIt()
    {
        // Arrange
        var min = Any.Int(1, 4000);

        // Act
        var posts = PostBuilder.Build(Channel, [TgMessageFactory.Text(1, Any.Text(min))], OptionsFactory.Default(o => o.MinPostChars = min));

        // Assert
        Assert.Single(posts);
    }

    [Fact]
    public void Build_WhenMessageIsLongerThanMaxPostChars_TruncatesText()
    {
        // Arrange
        var max = Any.Int(80, 4000);

        // Act
        var posts = PostBuilder.Build(Channel, [TgMessageFactory.Text(1, Any.Text(Any.Int(max + 1, max + 5000)))], OptionsFactory.Default(o => o.MaxPostChars = max));

        // Assert
        Assert.Equal(max, Assert.Single(posts).Text.Length);
    }

    [Fact]
    public void Build_WhenSourceIsChannel_SetsUrlKeysAndNewStatusWithoutAuthor()
    {
        // Arrange: message N is N minutes old, so any id below 480 keeps it on the day of TestClock.Now (08:00)
        var id = Any.Int(1, 479);

        // Act
        var post = Assert.Single(PostBuilder.Build(Channel, [TgMessageFactory.Text(id, author: Any.String("author"))], OptionsFactory.Default()));

        // Assert
        Assert.Equivalent(new
        {
            Url = $"https://t.me/{Channel.Username}/{id}",
            RowKey = $"{Channel.Username}_{id}",
            PartitionKey = "2026-11-24",
            SourceType = SourceType.Channel,
            MessageCount = 1,
            Author = (string?)null,
            Status = PostStatus.New,
        }, post);
    }

    [Fact]
    public void Build_WhenSourceIsChannel_NeverBundlesMessages()
    {
        // Arrange
        var count = Any.Int(1, 100);

        // Act
        var posts = PostBuilder.Build(Channel, TgMessageFactory.Many(count), OptionsFactory.Default());

        // Assert
        Assert.Equal(count, posts.Count);
        Assert.All(posts, p => Assert.Equal(1, p.MessageCount));
    }

    [Fact]
    public void Build_WhenGroupIsQuiet_KeepsMessagesSeparateWithTheirAuthor()
    {
        // Arrange
        var author = Any.String("author");
        var messages = Enumerable.Range(1, 5).Select(i => TgMessageFactory.Text(i, author: author));

        // Act
        var posts = PostBuilder.Build(Group, messages, OptionsFactory.Default(o => o.MaxItemsPerGroup = 5));

        // Assert
        Assert.Equal(5, posts.Count);
        Assert.All(posts, p => Assert.Equivalent(new { Author = author, MessageCount = 1 }, p));
    }

    [Fact]
    public void Build_WhenGroupIsBusy_SplitsItIntoAtMostMaxItemsPerGroupBundlesWithoutLosingMessages()
    {
        // Act
        var posts = PostBuilder.Build(Group, TgMessageFactory.Many(200), OptionsFactory.Default(o => o.MaxItemsPerGroup = 5));

        // Assert
        Assert.Equal(5, posts.Count);
        Assert.All(posts, p => Assert.Equal(40, p.MessageCount));
    }

    [Fact]
    public void Build_WhenBundling_PutsMostEngagingMessageFirstAndLinksToIt()
    {
        // Arrange
        TgMessage[] messages =
        [
            TgMessageFactory.Text(1, "Звичайне повідомлення про щось нейтральне", author: "bob"),
            TgMessageFactory.Text(2, "Ключова новина, яку всі обговорюють", author: "ann", engagement: 50),
            TgMessageFactory.Text(3, "Ще одна репліка в чаті", author: "bob"),
        ];
        var options = OptionsFactory.Default(o =>
        {
            o.MaxItemsPerGroup = 1;
            o.MinPostChars = 1;
        });

        // Act
        var post = Assert.Single(PostBuilder.Build(Group, messages, options));

        // Assert
        Assert.StartsWith("ann: Ключова новина", post.Text);
        Assert.Equivalent(new { Url = "https://t.me/chat/2", RowKey = "chat_1-3", PostId = 3, MessageCount = 3 }, post);
    }

    [Fact]
    public void Build_WhenBundleIsLong_KeepsTextWithinMaxBundleChars()
    {
        // Arrange
        var options = OptionsFactory.Default(o =>
        {
            o.MaxItemsPerGroup = 1;
            o.MaxBundleChars = 1000;
        });

        // Act
        var post = Assert.Single(PostBuilder.Build(Group, TgMessageFactory.Many(100, length: 200), options));

        // Assert
        Assert.True(post.Text.Length <= 1000);
        Assert.Equal(100, post.MessageCount);
    }

    [Fact]
    public void Build_WhenMaxPostCharsIsLargerThanMaxBundleChars_StillKeepsBundleWithinMaxBundleChars()
    {
        // Arrange
        var options = OptionsFactory.Default(o =>
        {
            o.MaxItemsPerGroup = 1;
            o.MaxPostChars = 1500;
            o.MaxBundleChars = 300;
        });

        // Act
        var post = Assert.Single(PostBuilder.Build(Group, TgMessageFactory.Many(10, length: 500), options));

        // Assert
        Assert.True(post.Text.Length <= 300);
    }

    [Fact]
    public void Build_WhenChunkingLeavesOneShortMessage_SkipsItByMinimumLength()
    {
        // Arrange: chunks of 2, 2, 2 and a short 1
        var messages = TgMessageFactory.Many(6).Append(TgMessageFactory.Text(7, "коротко"));

        // Act
        var posts = PostBuilder.Build(Group, messages, OptionsFactory.Default(o => o.MaxItemsPerGroup = 5));

        // Assert
        Assert.Equal(3, posts.Count);
        Assert.All(posts, p => Assert.Equal(2, p.MessageCount));
    }
}
