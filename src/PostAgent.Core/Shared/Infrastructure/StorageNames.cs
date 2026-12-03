
namespace PostAgent.Shared.Infrastructure;

// Every Azure Storage resource the app uses, in one place. Shared by the features and by TgLogin,
// so that Shared/ never has to reference a feature to create the resources.
public static class StorageNames
{
    public const string PostsTable = "Posts";
    public const string CursorsTable = "ChannelState";
    public const string ChatBindingTable = "ChatBinding";
    // Collected posts on their way to the deduplication stage, which drops near-duplicates and passes the rest to ScoringQueue (ADR-0023, ADR-0024).
    public const string DeduplicationQueue = "to-deduplicate";
    public const string ScoringQueue = "to-score";
    // A topic that just started to be followed, and the alerts the scorer decided to send (ADR-0024). Made by Terraform.
    public const string TopicsToFollowQueue = "topics-to-follow";
    public const string AlertQueue = "to-alert";
    public const string RunNowQueue = "run-now";
    public const string ChatQueue = "chat-messages";
    // /digest: a request for a digest of a period, answered to the chat that asked. Made by Terraform (the scale controller needs it to exist).
    public const string DigestRequestQueue = "digest-requests";
    // "The daily summaries are written": the cleanup starts only from this message. Made by Terraform (the scale controller needs it to exist).
    public const string CleanupRequestQueue = "cleanup-requests";
    // Every queue a function is triggered by. After maxDequeueCount failed tries (host.json) the host moves a message to "<queue>-poison",
    // where nothing reads it: the digest warns while any of these holds messages (IPoisonQueues).
    public static readonly IReadOnlyList<string> TriggerQueues =
    [
        DeduplicationQueue, ScoringQueue, TopicsToFollowQueue, AlertQueue, ChatQueue, DigestRequestQueue, CleanupRequestQueue, LoginQueue, RunNowQueue,
    ];

    public static string PoisonQueue(string queue) => queue + "-poison";

    public const string ChatStateContainer = "chat-state";
    // One conversation per chat (ADR-0014). The old single blob, "current.json", is only deleted by the cleanup once it is stale.
    public static string ChatStateBlobName(long chatId) => chatId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json";
    public const string SettingsContainer = "settings";
    public const string SettingsBlob = "overrides.json";

    // The reader's likes and dislikes of posts (recorded by the chat agent), shared by every chat; the scoring reads it.
    public const string FeedbackBlob = "feedback.json";

    // The vectors of the followed topics (ADR-0024), written by FollowTopicFunction, read by the alert decision.
    public const string FollowedTopicsBlob = "followed-topics.json";

    // The lock of the alert decision: one decision at a time, so the cooldown of a group holds across parallel batches.
    public const string AlertDecisionLockBlob = "locks/alert-decision.lock";

    // The lock of the duplicate check (ADR-0023), in the settings container: one queue message at a time.
    public const string DeduplicationLockBlob = "locks/deduplication.lock";

    // The lock of one chat's turns, in the settings container (the chat-state container is swept by the cleanup): one turn per chat at a time.
    public static string ChatTurnLockBlob(long chatId) => $"locks/chat/{chatId.ToString(System.Globalization.CultureInfo.InvariantCulture)}.lock";

    // Long memory (ADR-0018): one small summary per day, and the tokens the models used. In the settings container, under a prefix.
    public static string DailyStatsBlobName(string day) => $"stats/daily/{day}.json";
    public const string DailyStatsPrefix = "stats/daily/";
    public const string UsageBlob = "stats/usage.json";

    // What the chat agent keeps about one chat's reader (ADR-0022): one Markdown blob per note; a chat never reads another chat's notes.
    public static string ReaderMemoryPrefix(long chatId) => $"reader-memory/{chatId.ToString(System.Globalization.CultureInfo.InvariantCulture)}/";

    // The reader profile of ADR-0015, replaced by the reader memory: only read once to be moved into a note, then deleted.
    public static string LegacyProfileBlobName(long chatId) => $"profile/{chatId.ToString(System.Globalization.CultureInfo.InvariantCulture)}.txt";
    public const string SessionBlob = "wtelegram.session";
    public const string CollectionLockBlob = "collect.lock";
    // The sign-in from the bot that is in progress (ADR-0016); it may hold a login code for a few minutes.
    public const string LoginAttemptBlob = "login-attempt.json";
    public const string LoginQueue = "tg-login";
    public const string DefaultSessionContainer = "tg-session";
}
