using System.Text.Json;
using PostAgent.Shared.Chat;

namespace PostAgent.TestKit.Chat;

// Conversations as the chat state store keeps them.
public static class ChatStateFactory
{
    // An agent session as the agent serializes it; its content does not matter to the store.
    public static JsonElement Session(string json = "{}") => JsonDocument.Parse(json).RootElement.Clone();

    public static ReportSnapshot Report(string reportId = "r1") => new(reportId, TestClock.Now, "Огляд", [], []);

    // A conversation about digest "reportId": one handled update (7) and, unless withSession is false, an agent session.
    public static ChatState Conversation(string reportId = "r1", bool withSession = true, params string[] albums) =>
        new(Report(reportId), [7L], withSession ? Session() : null) { AlbumIds = albums };

    // A conversation started before the first digest.
    public static ChatState BeforeAnyDigest() => new(ReportSnapshot.None(TestClock.Now), [], null);

    public static ChatStateHandle Handle(ChatState state, string etag = "1") => new(state, etag);
}
