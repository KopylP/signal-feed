using System.Text.Json;
using PostAgent.Shared.Chat;

namespace PostAgent.TestKit.Chat;

// Conversations as the chat state store keeps them.
public static class ChatStateFactory
{
    // An agent session as the agent serializes it; its content does not matter to the store.
    public static JsonElement Session(string json = "{}") => JsonDocument.Parse(json).RootElement.Clone();

    // A digest the conversation is about: any id unless the test names one (ADR-0033).
    public static ReportSnapshot Report(string? reportId = null) => new(reportId ?? Any.String("report-"), TestClock.Now, Any.String("Огляд"), [], []);

    // A conversation about digest "reportId": one handled update and, unless withSession is false, an agent session.
    public static ChatState Conversation(string? reportId = null, bool withSession = true, params string[] albums) =>
        new(Report(reportId), [Any.Of<long>()], withSession ? Session() : null) { AlbumIds = albums };

    // A conversation started before the first digest.
    public static ChatState BeforeAnyDigest() => new(ReportSnapshot.None(TestClock.Now), [], null);

    public static ChatStateHandle Handle(ChatState state, string? etag = null) => new(state, etag ?? Any.String("etag-"));
}
