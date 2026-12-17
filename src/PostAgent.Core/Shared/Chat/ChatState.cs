using System.Text.Json;

namespace PostAgent.Shared.Chat;

// The conversation about one digest: the snapshot, the last handled Telegram update ids, the serialized agent session
// and the last albums already answered (ADR-0030). Sets of ids, not a watermark: messages are handled in parallel, and Telegram may restart update ids.
public sealed record ChatState(ReportSnapshot Report, IReadOnlyList<long> ProcessedUpdateIds, JsonElement? Session)
{
    public const int MaxProcessedIds = 20;

    // An album arrives within seconds, so a few ids are enough to recognize its later updates.
    public const int MaxAlbumIds = 10;

    public IReadOnlyList<string> AlbumIds { get; init; } = [];

    public bool HasAlbum(string albumId) => AlbumIds.Contains(albumId, StringComparer.Ordinal);

    public ChatState WithAlbum(string albumId) => this with { AlbumIds = AlbumIds.Append(albumId).TakeLast(MaxAlbumIds).ToList() };

    // The reader asked to forget the conversation: the digest stays, so the next question starts a fresh thread about it.
    public ChatState WithoutSession() => this with { Session = null };

    public ChatState WithProcessed(long updateId, JsonElement session) =>
        this with
        {
            ProcessedUpdateIds = ProcessedUpdateIds.Append(updateId).TakeLast(MaxProcessedIds).ToList(),
            Session = session.Clone(),
        };
}
