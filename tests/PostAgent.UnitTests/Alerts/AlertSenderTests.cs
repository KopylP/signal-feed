using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Alerts;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Alerts;

public sealed class AlertSenderTests
{
    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();

    private AlertSender CreateSender() => new(_posts.Object, _notifier.Object, NullLogger<AlertSender>.Instance);

    private static AlertRequest Request(AlertKind kind, PostEntity post, string? topic = null) =>
        new(kind, [new AlertedPost(post.PartitionKey, post.RowKey, topic)]);

    [Fact]
    public async Task SendAsync_WhenGroupAlertIsDecided_SendsItAndMarksPostsSentWithoutAlertTime()
    {
        // Arrange
        var post = PostFactory.FromGroup();
        _posts.SetupStoredPosts(post);

        // Act
        await CreateSender().SendAsync(Request(AlertKind.Group, post), TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("Щось відбувається", Assert.Single(_notifier.Broadcasts()));
        _posts.VerifyMarkedSent(post);
    }

    [Fact]
    public async Task SendAsync_WhenTopicAlertIsDecided_SendsTopicEachPostMatched()
    {
        // Arrange
        var post = PostFactory.Scored();
        var topic = Any.String("topic");
        _posts.SetupStoredPosts(post);

        // Act
        await CreateSender().SendAsync(Request(AlertKind.Topic, post, topic), TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains($"Тема: «{topic}»", Assert.Single(_notifier.Broadcasts()));
    }

    [Fact]
    public async Task SendAsync_WhenSendFails_ThrowsAndMarksNothingSoQueueRetries()
    {
        // Arrange
        var post = PostFactory.Scored();
        _posts.SetupStoredPosts(post);
        _notifier.SetupBroadcastFailure(new InvalidOperationException(Any.String()));

        // Act
        var error = await Record.ExceptionAsync(() => CreateSender().SendAsync(Request(AlertKind.Topic, post, Any.String("topic")), TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        _posts.VerifyNeverMarkedSent();
    }

    [Fact]
    public async Task SendAsync_WhenDeliveredPostsCannotBeMarked_DoesNotThrowSoAlertIsNotSentAgain()
    {
        // Arrange
        var post = PostFactory.Scored();
        _posts.SetupStoredPosts(post);
        _posts.SetupMarkSentFailure(new InvalidOperationException(Any.String()));

        // Act
        var error = await Record.ExceptionAsync(() => CreateSender().SendAsync(Request(AlertKind.Topic, post, Any.String("topic")), TestContext.Current.CancellationToken));

        // Assert
        Assert.Null(error);
        Assert.Single(_notifier.Broadcasts());
    }

    [Fact]
    public async Task SendAsync_WhenPostsAreGone_SendsNothing()
    {
        // Arrange
        _posts.SetupStoredPosts();

        // Act
        await CreateSender().SendAsync(Request(AlertKind.Group, PostFactory.Scored()), TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(_notifier.Broadcasts());
        _posts.VerifyNeverMarkedSent();
    }
}
