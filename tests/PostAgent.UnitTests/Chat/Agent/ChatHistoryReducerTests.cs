using Microsoft.Extensions.AI;
using PostAgent.Chat.Agent;

namespace PostAgent.UnitTests.Chat.Agent;

public sealed class ChatHistoryReducerTests
{
    private static ChatMessage User(string text) => new(ChatRole.User, text);
    private static ChatMessage Assistant(string text) => new(ChatRole.Assistant, text);
    private static ChatMessage Call(string id) => new(ChatRole.Assistant, [new FunctionCallContent(id, "get_post")]);
    private static ChatMessage Result(string id) => new(ChatRole.Tool, [new FunctionResultContent(id, "ok")]);

    private static async Task<List<ChatMessage>> ReduceAsync(int max, params ChatMessage[] messages) =>
        (await new ChatHistoryReducer(max).ReduceAsync(messages, TestContext.Current.CancellationToken)).ToList();

    [Fact]
    public async Task ReduceAsync_WhenHistoryIsShort_LeavesItAlone()
    {
        // Act
        var reduced = await ReduceAsync(10, User("report"), User("q"), Assistant("a"));

        // Assert
        Assert.Equal(["report", "q", "a"], reduced.Select(m => m.Text));
    }

    [Fact]
    public async Task ReduceAsync_WhenHistoryIsLong_KeepsDigestMessageAndLatest()
    {
        // Act
        var reduced = await ReduceAsync(4, User("report"), User("q1"), Assistant("a1"), User("q2"), Assistant("a2"), User("q3"));

        // Assert
        Assert.Equal(["report", "q2", "a2", "q3"], reduced.Select(m => m.Text));
    }

    [Fact]
    public async Task ReduceAsync_WhenCutFallsBetweenCallAndResult_NeverKeepsResultWithoutCall()
    {
        // Act: counting alone would keep report, Result(c1), Assistant("a1"), User("q2").
        var reduced = await ReduceAsync(4, User("report"), User("q1"), Call("c1"), Result("c1"), Assistant("a1"), User("q2"));

        // Assert
        Assert.Equal("report", reduced[0].Text);
        Assert.NotEqual(ChatRole.Tool, reduced[1].Role);
        Assert.Equal("q2", reduced[^1].Text);
        var calls = reduced.SelectMany(m => m.Contents.OfType<FunctionCallContent>()).Select(c => c.CallId).ToHashSet();
        Assert.All(reduced.SelectMany(m => m.Contents.OfType<FunctionResultContent>()), r => Assert.Contains(r.CallId, calls));
    }
}
