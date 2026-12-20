using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Scoring;
using PostAgent.Shared.Alerts;
using PostAgent.Shared.Posts;
using PostAgent.TestKit;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Scoring;

public sealed class ScoringStageTests
{
    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<IPostScorer> _scorer = new();
    private readonly Mock<IAlertDecider> _alerts = new();

    private ScoringStage CreateStage() => new(_posts.Object, _scorer.Object, _alerts.Object, NullLogger<ScoringStage>.Instance);

    // The scorer scores every post it gets, except those named here, which it reports as missing.
    private void SetupScorer(params string[] skipped) =>
        _scorer.Setup(s => s.ScoreAsync(It.IsAny<IReadOnlyList<PostEntity>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<PostEntity> batch, CancellationToken _) =>
            {
                foreach (var post in batch.Where(p => !skipped.Contains(p.RowKey)))
                {
                    post.Status = PostStatus.Scored;
                    post.Score = Any.Int(0, 10);
                }

                return skipped;
            });

    private void VerifyScoresSaved(params PostEntity[] expected) =>
        _posts.Verify(p => p.SaveScoresAsync(
            It.Is<IEnumerable<PostEntity>>(saved => saved.SequenceEqual(expected)), It.IsAny<CancellationToken>()), Times.Once);

    [Fact]
    public async Task ScoreAsync_WhenPostsAreNew_ScoresSavesAndDecidesTheirAlerts()
    {
        // Arrange
        var a = PostFactory.Unscored();
        var b = PostFactory.Unscored();
        _posts.SetupStoredPosts(a, b);
        SetupScorer();

        // Act
        await CreateStage().ScoreAsync([a.ToRef(), b.ToRef()], TestContext.Current.CancellationToken);

        // Assert
        VerifyScoresSaved(a, b);
        _alerts.Verify(d => d.DecideAsync(
            It.Is<IReadOnlyList<PostEntity>>(scored => scored.SequenceEqual(new[] { a, b })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScoreAsync_WhenPostIsAlreadyScored_DoesNothing()
    {
        // Arrange
        var scored = PostFactory.Scored();
        _posts.SetupStoredPosts(scored);

        // Act
        await CreateStage().ScoreAsync([scored.ToRef()], TestContext.Current.CancellationToken);

        // Assert
        _scorer.Verify(s => s.ScoreAsync(It.IsAny<IReadOnlyList<PostEntity>>(), It.IsAny<CancellationToken>()), Times.Never);
        _posts.Verify(p => p.SaveScoresAsync(It.IsAny<IEnumerable<PostEntity>>(), It.IsAny<CancellationToken>()), Times.Never);
        _alerts.Verify(d => d.DecideAsync(It.IsAny<IReadOnlyList<PostEntity>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ScoreAsync_WhenModelSkipsPost_SavesTheOthersThenThrowsSoOnlySkippedOneIsRetried()
    {
        // Arrange
        var a = PostFactory.Unscored();
        var b = PostFactory.Unscored();
        _posts.SetupStoredPosts(a, b);
        SetupScorer(skipped: b.RowKey);

        // Act
        var error = await Record.ExceptionAsync(() => CreateStage().ScoreAsync([a.ToRef(), b.ToRef()], TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Contains(b.RowKey, error.Message);
        VerifyScoresSaved(a);
    }

    [Fact]
    public async Task ScoreAsync_WhenAlertDecisionFails_StillSucceeds()
    {
        // Arrange
        var a = PostFactory.Unscored();
        _posts.SetupStoredPosts(a);
        SetupScorer();
        _alerts.Setup(d => d.DecideAsync(It.IsAny<IReadOnlyList<PostEntity>>(), It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException(Any.String()));

        // Act
        var error = await Record.ExceptionAsync(() => CreateStage().ScoreAsync([a.ToRef()], TestContext.Current.CancellationToken));

        // Assert
        Assert.Null(error);
        VerifyScoresSaved(a);
    }
}
