using Azure.Data.Tables;
using Microsoft.Extensions.Logging.Abstractions;
using PostAgent.IntegrationTests.Azurite;
using PostAgent.Shared.Infrastructure;
using PostAgent.Shared.Posts;
using PostAgent.Shared.Posts.Infrastructure;
using PostAgent.TestKit;

namespace PostAgent.IntegrationTests.Shared.Posts.Infrastructure;

[Collection(AzuriteCollection.Name)]
public sealed class PostRepositoryTests(AzuriteFixture azurite) : IAsyncLifetime
{
    private readonly TableServiceClient _tables = azurite.CreateTableServiceClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private TableClient Table => _tables.GetTableClient(StorageNames.PostsTable);

    private PostRepository Repository() => new(_tables, NullLogger<PostRepository>.Instance);

    public async ValueTask InitializeAsync()
    {
        await azurite.ResetAsync(Ct);
        await Table.CreateAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // The posts as stored, with the ETag a stage reads them with.
    private async Task<PostEntity[]> StoreAsync(params PostEntity[] posts)
    {
        foreach (var post in posts)
        {
            await Table.AddEntityAsync(post, Ct);
        }

        return [.. await Repository().GetAsync(posts.Select(p => new PostRef(p.PartitionKey, p.RowKey)), Ct)];
    }

    private async Task<PostEntity> ReadAsync(PostEntity post) => (await Table.GetEntityAsync<PostEntity>(post.PartitionKey, post.RowKey, cancellationToken: Ct)).Value;

    private static PostEntity Scored(PostEntity read, int score)
    {
        read.ApplyScore(new PostScore(read.RowKey, score, "Нова тема", "Нова причина", null), new HashSet<string>());
        return read;
    }

    [Fact]
    public async Task AddIfMissingAsync_WhenPostIsStored_KeepsStoredOne()
    {
        // Arrange
        await StoreAsync(PostFactory.Scored("a", score: 9));

        // Act
        await Repository().AddIfMissingAsync(PostFactory.Unscored("a"), Ct);

        // Assert
        var stored = await ReadAsync(PostFactory.Unscored("a"));
        Assert.Equal((PostStatus.Scored, (int?)9), (stored.Status, stored.Score));
    }

    [Fact]
    public async Task GetAsync_ForMoreThanOneReadGroup_KeepsOrderAndSkipsMissingPosts()
    {
        // Arrange
        var keys = Enumerable.Range(0, 45).Select(i => $"p{i:00}").ToList();
        await StoreAsync([.. keys.Where((_, i) => i % 3 != 0).Select(k => PostFactory.Scored(k))]);
        var asked = keys.AsEnumerable().Reverse().Select(k => new PostRef(PostFactory.Scored(k).PartitionKey, k));

        // Act
        var posts = await Repository().GetAsync(asked, Ct);

        // Assert
        Assert.Equal(keys.Where((_, i) => i % 3 != 0).Reverse(), posts.Select(p => p.RowKey));
    }

    [Fact]
    public async Task GetSinceAsync_ForTime_ReturnsPostsPublishedSinceThen()
    {
        // Arrange
        await StoreAsync(PostFactory.Scored("old", hoursAgo: 30), PostFactory.Scored("before", hoursAgo: 3), PostFactory.Scored("after", hoursAgo: 1));

        // Act
        var posts = await Repository().GetSinceAsync(TestClock.Now.AddHours(-2), TestClock.Now, PostFields.All, Ct);

        // Assert
        Assert.Equal(["after"], posts.Select(p => p.RowKey));
    }

    [Fact]
    public async Task GetSinceAsync_ForMetadata_LeavesOutTextAndVector()
    {
        // Arrange
        var post = PostFactory.Scored("a", text: "текст поста");
        post.Embedding = [1, 2, 3, 4];
        await StoreAsync(post);

        // Act
        var read = Assert.Single(await Repository().GetSinceAsync(TestClock.Now.AddHours(-2), TestClock.Now, PostFields.Metadata, Ct));

        // Assert
        Assert.Equivalent(new { Text = string.Empty, Embedding = (byte[]?)null, Score = (int?)5, Topic = "Тема", Url = "https://t.me/src/1" }, read);
    }

    [Fact]
    public async Task SaveScoresAsync_WhenRowWasUnchanged_WritesScore()
    {
        // Arrange
        var read = (await StoreAsync(PostFactory.Unscored("a")))[0];

        // Act
        await Repository().SaveScoresAsync([Scored(read, 8)], Ct);

        // Assert
        Assert.Equivalent(new { Status = PostStatus.Scored, Score = (int?)8, Topic = "Нова тема", Reason = "Нова причина" }, await ReadAsync(read));
    }

    [Fact]
    public async Task SaveScoresAsync_WhenRowChangedMeanwhile_KeepsThatChangeAndSavesTheRest()
    {
        // Another delivery of the same posts wrote first: that result stands.
        // Arrange
        var read = await StoreAsync(PostFactory.Unscored("a"), PostFactory.Unscored("b"));
        await Repository().SaveScoresAsync([Scored(await ReadAsync(read[0]), 3)], Ct);

        // Act
        await Repository().SaveScoresAsync([Scored(read[0], 9), Scored(read[1], 7)], Ct);

        // Assert
        Assert.Equal((3, 7), ((await ReadAsync(read[0])).Score, (await ReadAsync(read[1])).Score));
    }

    [Fact]
    public async Task SaveScoresAsync_WhenPostWasDeletedMeanwhile_SavesTheRest()
    {
        // Arrange
        var read = await StoreAsync(PostFactory.Unscored("a"), PostFactory.Unscored("b"));
        await Table.DeleteEntityAsync(read[0].PartitionKey, read[0].RowKey, cancellationToken: Ct);

        // Act
        await Repository().SaveScoresAsync([Scored(read[0], 9), Scored(read[1], 7)], Ct);

        // Assert
        Assert.Equal(7, (await ReadAsync(read[1])).Score);
        Assert.False((await Table.GetEntityIfExistsAsync<PostEntity>(read[0].PartitionKey, "a", cancellationToken: Ct)).HasValue);
    }

    [Fact]
    public async Task MarkAlertDecidedAsync_WhenRowChangedMeanwhile_StillWritesMarks()
    {
        // Arrange
        var stale = (await StoreAsync(PostFactory.Scored("a")))[0];
        await Repository().SaveScoresAsync([Scored(await ReadAsync(stale), 9)], Ct);
        stale.AlertedAt = TestClock.Now;
        stale.WatchAlertedAt = TestClock.Now;

        // Act
        await Repository().MarkAlertDecidedAsync([stale], Ct);

        // Assert
        Assert.Equivalent(new { Score = (int?)9, AlertedAt = (DateTimeOffset?)TestClock.Now, WatchAlertedAt = (DateTimeOffset?)TestClock.Now }, await ReadAsync(stale));
    }

    [Fact]
    public async Task MarkSentAsync_WithAlertTime_MarksPostSentAndAlerted()
    {
        // Arrange
        var read = (await StoreAsync(PostFactory.Scored("a")))[0];

        // Act
        await Repository().MarkSentAsync([read], TestClock.Now, Ct);

        // Assert
        Assert.Equivalent(new { Status = PostStatus.Sent, AlertedAt = (DateTimeOffset?)TestClock.Now }, await ReadAsync(read));
    }

    [Fact]
    public async Task DeleteOlderThanAsync_ForCutoff_DeletesEveryPostOfEarlierDays()
    {
        // More than one transaction (100) in a partition.
        // Arrange
        await StoreAsync([.. Enumerable.Range(0, 150).Select(i => PostFactory.Scored($"old{i:000}", hoursAgo: 72))]);
        await StoreAsync(PostFactory.Scored("yesterday", hoursAgo: 24), PostFactory.Scored("today", hoursAgo: 1));

        // Act
        var deleted = await Repository().DeleteOlderThanAsync(TestClock.Now.AddDays(-1), Ct);

        // Assert
        Assert.Equal(150, deleted);
        var left = await Table.QueryAsync<TableEntity>(cancellationToken: Ct).ToListAsync(Ct);
        Assert.Equal(["today", "yesterday"], left.Select(e => e.RowKey).Order());
    }
}
