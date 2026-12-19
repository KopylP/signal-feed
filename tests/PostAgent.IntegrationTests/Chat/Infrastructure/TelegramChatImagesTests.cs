using Microsoft.Extensions.Options;
using PostAgent.Chat.Infrastructure;
using PostAgent.Chat.Intake;
using PostAgent.IntegrationTests.TelegramApi;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Chat.Infrastructure;

[Collection(TelegramApiCollection.Name)]
public sealed class TelegramChatImagesTests(TelegramBotApiStub telegram) : IAsyncLifetime
{
    private const string FilePath = "photos/file_1.jpg";

    private static readonly QuestionImage Photo = new("photo-1", "image/jpeg");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        telegram.Reset();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        telegram.VerifyEveryRequestWasStubbed();
        return ValueTask.CompletedTask;
    }

    private TelegramChatImages Images() =>
        new(telegram.CreateHttpClient(), Options.Create(OptionsFactory.Valid(o => o.TelegramBotToken = TelegramBotApiStub.Token)));

    [Fact]
    public async Task DownloadAsync_WhenFileIsWithinLimit_ReturnsItsBytesWithMediaType()
    {
        // Arrange
        telegram.GetFile.Responds("Responses/Telegram/getFile.photo.json");
        telegram.ServesFile(FilePath, [1, 2, 3]);

        // Act
        var image = await Images().DownloadAsync(Photo, Ct);

        // Assert
        Assert.Equal([1, 2, 3], image.Data.ToArray());
        Assert.Equal("image/jpeg", image.MediaType);
        Assert.Equal("photo-1", Assert.Single(telegram.GetFile.Requests()).GetProperty("file_id").GetString());
    }

    [Fact]
    public async Task DownloadAsync_WhenFileIsOverLimit_ThrowsWithoutDownloading()
    {
        // Arrange
        telegram.GetFile.Responds("Responses/Telegram/getFile.too-big.json");

        // Act
        var error = await Record.ExceptionAsync(() => Images().DownloadAsync(Photo, Ct));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Empty(telegram.Downloads());
    }
}
