using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Scoring.Infrastructure;
using PostAgent.Shared.Feedback;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Scoring.Infrastructure;

public sealed class PostScorerTests
{
    private const string TwoScores = "Responses/OpenAI/scores.two-posts.json";

    private readonly Mock<IChatClient> _chat = new();
    private readonly Mock<IFeedbackStore> _feedback = new();

    public PostScorerTests()
    {
        _chat.SetupAnswer(TwoScores);
        _feedback.Setup(f => f.LoadAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    private PostScorer CreateScorer(Action<AgentOptions>? configure = null) =>
        new(_chat.Object, PromptsFactory.Default(), _feedback.Object, EffectiveOptionsFactory.From(OptionsFactory.Default(configure)).Object,
            NullLogger<PostScorer>.Instance);

    private void SetupOneVote() =>
        _feedback.Setup(f => f.LoadAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new FeedbackItem("d/a", "chan", "Оновлення Google", FeedbackVote.Up, TestClock.Now)]);

    private string UserMessage() => _chat.SingleRequest().Messages[1].Text;

    [Fact]
    public async Task ScoreAsync_WhenReaderHasVoted_PutsVotesBeforePosts()
    {
        // Arrange
        SetupOneVote();

        // Act
        await CreateScorer().ScoreAsync([PostFactory.Unscored("src_1")], TestContext.Current.CancellationToken);

        // Assert
        var user = UserMessage();
        Assert.StartsWith("<reader_feedback>\n+ Оновлення Google (@chan)\n</reader_feedback>", user);
        Assert.True(user.IndexOf("src_1", StringComparison.Ordinal) > user.IndexOf("</reader_feedback>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ScoreAsync_WhenThereAreNoVotes_SendsOnlyPosts()
    {
        // Act
        await CreateScorer().ScoreAsync([PostFactory.Unscored("src_1")], TestContext.Current.CancellationToken);

        // Assert
        Assert.DoesNotContain("reader_feedback", UserMessage());
    }

    [Fact]
    public async Task ScoreAsync_WhenFeedbackIsSwitchedOff_SendsNoVotes()
    {
        // Arrange
        SetupOneVote();

        // Act
        await CreateScorer(o => o.FeedbackEnabled = false).ScoreAsync([PostFactory.Unscored("src_1")], TestContext.Current.CancellationToken);

        // Assert
        Assert.DoesNotContain("reader_feedback", UserMessage());
        _feedback.Verify(f => f.LoadAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ScoreAsync_WhenVotesCannotBeRead_StillScoresPosts()
    {
        // Arrange
        _feedback.Setup(f => f.LoadAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("storage down"));
        PostEntity[] posts = [PostFactory.Unscored("src_1"), PostFactory.Unscored("src_2")];

        // Act
        var missing = await CreateScorer().ScoreAsync(posts, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(missing);
        Assert.Equal(9, posts[0].Score);
    }

    [Fact]
    public async Task ScoreAsync_WhenModelAnswers_AppliesItsScores()
    {
        // Arrange
        PostEntity[] posts = [PostFactory.Unscored("src_1"), PostFactory.Unscored("src_2")];

        // Act
        var missing = await CreateScorer().ScoreAsync(posts, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(missing);
        Assert.Equal([9, 3], posts.Select(p => p.Score));
        Assert.Equal("src_1", posts[1].DuplicateOf);
    }

    [Fact]
    public async Task ScoreAsync_WhenModelSkipsPost_ReportsIt()
    {
        // Act
        var missing = await CreateScorer().ScoreAsync([PostFactory.Unscored("src_1"), PostFactory.Unscored("src_9")], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["src_9"], missing);
    }

    [Fact]
    public async Task ScoreAsync_Always_SendsSystemPromptFirstAndAsksForStrictStructuredOutput()
    {
        // Arrange
        var post = PostFactory.Unscored("src_1", text: "Текст посту");

        // Act
        await CreateScorer().ScoreAsync([post], TestContext.Current.CancellationToken);

        // Assert
        var (messages, options) = _chat.SingleRequest();
        Assert.Equal([ChatRole.System, ChatRole.User], messages.Select(m => m.Role));
        Assert.Contains("## Scale", messages[0].Text);
        Assert.Contains("src_1", messages[1].Text);
        Assert.Contains("Текст посту", messages[1].Text); // Cyrillic, not \uXXXX
        Assert.Equal(true, options?.AdditionalProperties?["strict"]);
        Assert.NotNull(options?.ResponseFormat);
    }

    [Fact]
    public async Task ScoreAsync_WhenAnswerIsNotJson_ThrowsSoQueueRetries()
    {
        // Arrange
        _chat.SetupAnswer("Responses/OpenAI/scores.not-json.txt");

        // Act
        var error = await Record.ExceptionAsync(() => CreateScorer().ScoreAsync([PostFactory.Unscored("src_1")], TestContext.Current.CancellationToken));

        // Assert
        Assert.NotNull(error);
    }

    [Fact]
    public async Task ScoreAsync_Always_GrowsOutputLimitWithNumberOfPosts()
    {
        // Act
        await CreateScorer().ScoreAsync([PostFactory.Unscored("src_1"), PostFactory.Unscored("src_2")], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1600, _chat.SingleRequest().Options?.MaxOutputTokens);
    }

    [Fact]
    public async Task ScoreAsync_WhenAnswerIsCutOffAtOutputLimit_ThrowsClearError()
    {
        // Arrange
        _chat.SetupAnswer("Responses/OpenAI/scores.cut-off.json", ChatFinishReason.Length);

        // Act
        var error = await Record.ExceptionAsync(() => CreateScorer().ScoreAsync([PostFactory.Unscored("src_1")], TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Contains("output limit", error.Message);
    }
}
