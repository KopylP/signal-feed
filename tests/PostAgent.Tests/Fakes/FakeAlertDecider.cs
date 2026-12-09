using PostAgent.Shared.Alerts;
using PostAgent.Shared.Posts;

namespace PostAgent.Tests.Fakes;

internal sealed class FakeAlertDecider : IAlertDecider
{
    public List<IReadOnlyList<PostEntity>> Decisions { get; } = [];
    public List<(string Phrase, float[] Vector)> TopicDecisions { get; } = [];
    public Exception? Failure { get; set; }

    public Task DecideAsync(IReadOnlyList<PostEntity> scored, CancellationToken ct)
    {
        Decisions.Add(scored);
        return Failure is not null ? throw Failure : Task.CompletedTask;
    }

    public Task DecideTopicAsync(string phrase, float[] vector, CancellationToken ct)
    {
        TopicDecisions.Add((phrase, vector));
        return Task.CompletedTask;
    }
}
