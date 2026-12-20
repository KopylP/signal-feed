using PostAgent.Shared.Chat;
using PostAgent.Shared.Feedback;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class RatePostToolTests
{
    private static readonly string Topic = Any.String("Тема");
    private static readonly PostAgent.Shared.Posts.PostEntity Stored = StoredPost();
    private static readonly string Id = ChatPostId.Format(Stored.ToRef());

    private static PostAgent.Shared.Posts.PostEntity StoredPost()
    {
        var post = PostFactory.Scored();
        post.Topic = Topic;
        return post;
    }

    private static ChatToolServices Services(bool feedbackEnabled = true)
    {
        var services = new ChatToolServices(OptionsFactory.Valid(o => o.FeedbackEnabled = feedbackEnabled));
        services.Posts.SetupStoredPosts(Stored);
        return services;
    }

    private static Task<string> RateAsync(ChatToolServices services, string id, bool liked) =>
        new ToolShim(services.Turn().Tools).RatePost(id, liked, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(true, FeedbackVote.Up)]
    [InlineData(false, FeedbackVote.Down)]
    public async Task RatePost_WhenPostIsStored_RecordsVoteWithSourceAndTopicAtOnce(bool liked, FeedbackVote vote)
    {
        // Arrange
        var services = Services();

        // Act
        var answer = await RateAsync(services, Id, liked);

        // Assert
        Assert.StartsWith("Done", answer);
        services.Feedback.Verify(f => f.RecordAsync(new FeedbackItem(Id, Stored.Source, Topic, vote, TestClock.Now), It.IsAny<CancellationToken>()), Times.Once);
        services.VerifyNothingSaved(); // no plan and no proposal: nothing waits for a tap
    }

    [Theory]
    [InlineData("2026-11-24/missing_1")] // the shape of an id, but no such post
    [InlineData("not an id")]
    public async Task RatePost_WhenPostIsUnknown_RecordsNothingAndTellsAgent(string id)
    {
        // Arrange
        var services = Services();

        // Act
        var answer = await RateAsync(services, id, liked: true);

        // Assert
        Assert.Contains("Post not found", answer);
        Assert.Empty(services.Feedback.Invocations);
    }

    [Fact]
    public async Task RatePost_WhenFeedbackIsSwitchedOff_RecordsNothing()
    {
        // Arrange
        var services = Services(feedbackEnabled: false);

        // Act
        var answer = await RateAsync(services, Id, liked: true);

        // Assert
        Assert.Contains("switched off", answer);
        Assert.Empty(services.Feedback.Invocations);
    }

    [Fact]
    public async Task RatePost_WhenStorageFails_TellsAgentWithoutThrowing()
    {
        // Arrange
        var services = Services();
        services.Feedback.Setup(f => f.RecordAsync(It.IsAny<FeedbackItem>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException(Any.String()));

        // Act
        var answer = await RateAsync(services, Id, liked: true);

        // Assert
        Assert.StartsWith("Not saved", answer);
    }
}
