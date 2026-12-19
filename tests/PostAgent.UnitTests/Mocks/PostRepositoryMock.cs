using PostAgent.Shared.Posts;

namespace PostAgent.UnitTests.Mocks;

public static class PostRepositoryMock
{
    public static void SetupRecentPosts(this Mock<IPostRepository> posts, params PostEntity[] recent) =>
        posts.Setup(p => p.GetSinceAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<PostFields>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(recent);

    // GetAsync finds these posts by their keys; a key that is not here is gone (the cleanup deleted its day).
    public static void SetupStoredPosts(this Mock<IPostRepository> posts, params PostEntity[] stored) =>
        posts.Setup(p => p.GetAsync(It.IsAny<IEnumerable<PostRef>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<PostRef> refs, CancellationToken _) =>
                stored.Where(post => refs.Contains(post.ToRef())).ToList());

    public static void SetupReadFailure(this Mock<IPostRepository> posts, Exception failure) =>
        posts.Setup(p => p.GetSinceAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<PostFields>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

    public static void RecordMarksIn(this Mock<IPostRepository> posts, CallOrder order) =>
        posts.Setup(p => p.MarkSentAsync(It.IsAny<IEnumerable<PostEntity>>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("mark"))
            .Returns(Task.CompletedTask);

    // Once, with exactly these posts in this order, and no alert time: neither a digest nor the alert sender restarts a group's cooldown.
    public static void VerifyMarkedSent(this Mock<IPostRepository> posts, params PostEntity[] expected) =>
        posts.Verify(p => p.MarkSentAsync(
            It.Is<IEnumerable<PostEntity>>(sent => sent.SequenceEqual(expected)), null, It.IsAny<CancellationToken>()), Times.Once);

    public static void SetupMarkSentFailure(this Mock<IPostRepository> posts, Exception failure) =>
        posts.Setup(p => p.MarkSentAsync(It.IsAny<IEnumerable<PostEntity>>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

    public static void VerifyNeverMarkedAlertDecided(this Mock<IPostRepository> posts) =>
        posts.Verify(p => p.MarkAlertDecidedAsync(It.IsAny<IEnumerable<PostEntity>>(), It.IsAny<CancellationToken>()), Times.Never);

    public static void VerifyNeverMarkedSent(this Mock<IPostRepository> posts) =>
        posts.Verify(p => p.MarkSentAsync(It.IsAny<IEnumerable<PostEntity>>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>()), Times.Never);
}
