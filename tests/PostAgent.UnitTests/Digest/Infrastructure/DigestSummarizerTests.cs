using Microsoft.Extensions.AI;
using PostAgent.Digest;
using PostAgent.Digest.Infrastructure;
using PostAgent.TestKit;
using PostAgent.TestKit.Digest;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Digest.Infrastructure;

public sealed class DigestSummarizerTests
{
    private readonly Mock<IChatClient> _chat = new();

    [Fact]
    public async Task SummarizeAsync_WhenModelAnswers_TiesSectionsToOurPostsAndKeepsOurLinks()
    {
        // Arrange
        _chat.SetupAnswer("Responses/OpenAI/digest-summary.one-headline.json");
        DigestItem[] items = [DigestItemFactory.Interesting("src_1"), DigestItemFactory.Interesting("src_2")];

        // Act
        var report = await CreateSummarizer().SummarizeAsync(items, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Головне", report.Overview);
        var headline = Assert.Single(report.Headlines);
        Assert.Equivalent(new { Text = "Суть", Why = "Чому" }, headline);
        Assert.Equal(items[0].Post.Url, headline.Post.Url);
        Assert.Equal("Нотатка", Assert.Single(report.ForMarketplace).Text);
        Assert.Equal("Варто прочитати", Assert.Single(report.Recommended).Text);
        Assert.Equal(["Перевірити"], report.NeedsVerification);
    }

    [Fact]
    public async Task SummarizeAsync_Always_SendsPostDataWithDateButWithoutLinksAndTrimsLongText()
    {
        // Arrange
        _chat.SetupAnswer("Responses/OpenAI/digest-summary.empty.json");
        var post = PostFactory.Scored("src_1", source: "badseo", hoursAgo: 2, text: new string('я', 5000));

        // Act
        await CreateSummarizer().SummarizeAsync([new DigestItem(post, IsInteresting: true)], TestContext.Current.CancellationToken);

        // Assert
        var (messages, options) = _chat.SingleRequest();
        using var json = System.Text.Json.JsonDocument.Parse(messages[1].Text);
        var sent = json.RootElement[0];
        Assert.Equal("src_1", sent.GetProperty("id").GetString());
        Assert.Equal("badseo", sent.GetProperty("source").GetString());
        Assert.Equal("2026-11-24", sent.GetProperty("published").GetString());
        Assert.True(sent.GetProperty("interesting").GetBoolean());
        Assert.Equal(1500, sent.GetProperty("text").GetString()?.Length);
        Assert.False(sent.TryGetProperty("url", out _));
        Assert.Equal(true, options?.AdditionalProperties?["strict"]);
    }

    [Fact]
    public async Task SummarizeAsync_WhenModelNamesOnlyUnknownPosts_Throws()
    {
        // Arrange: the job then falls back to the plain digest instead of an empty one that still marks the posts as sent.
        _chat.SetupAnswer("Responses/OpenAI/digest-summary.unknown-ids.json");
        DigestItem[] items = [DigestItemFactory.Interesting("src_1")];

        // Act
        var summarize = () => CreateSummarizer().SummarizeAsync(items, TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(summarize);
    }

    [Fact]
    public async Task SummarizeAsync_WhenModelNamesNoPostOnWeakDay_AcceptsItAndCountsPostAsSkipped()
    {
        // Arrange
        _chat.SetupAnswer("Responses/OpenAI/digest-summary.quiet-day.json");
        DigestItem[] items = [DigestItemFactory.NotInteresting("src_1")];

        // Act
        var report = await CreateSummarizer().SummarizeAsync(items, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(report.Headlines);
        Assert.Equal(1, report.Skipped.Other);
    }

    private DigestSummarizer CreateSummarizer() => new(_chat.Object, PromptsFactory.Default());
}
