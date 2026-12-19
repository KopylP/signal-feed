using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.Alerts;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.Posts;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Alerts;

public sealed class AlertSenderFunctionTests
{
    private readonly Mock<IPostRepository> _posts = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{"Kind":"Group"}""")]
    [InlineData("""{"Kind":"Unknown","Posts":[]}""")]
    public async Task Run_WhenMessageIsMalformed_DropsItWithoutThrowingSoItIsNotRetried(string message)
    {
        // Arrange
        var function = new AlertSenderFunction(
            new AlertSender(_posts.Object, _notifier.Object, NullLogger<AlertSender>.Instance), NullLogger<AlertSenderFunction>.Instance);

        // Act
        var error = await Record.ExceptionAsync(() => function.Run(message, TestContext.Current.CancellationToken));

        // Assert
        Assert.Null(error);
        Assert.Empty(_notifier.Broadcasts());
        _posts.Verify(p => p.GetAsync(It.IsAny<IEnumerable<PostRef>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
