using PostAgent.Collecting;

namespace PostAgent.TestKit.Collecting;

// Telegram messages as the source reader returns them; message N is N minutes old, so a higher id is newer.
public static class TgMessageFactory
{
    public static TgMessage Text(int id, string? text = null, string? author = null, int engagement = 0) =>
        new(id, TestClock.Now.AddMinutes(-id), text ?? new string('x', 100), author, engagement, IsService: false);

    // A join, a pin, a title change: never a post.
    public static TgMessage Service(int id) => new(id, TestClock.Now.AddMinutes(-id), new string('x', 100), null, 0, IsService: true);

    // A photo or a sticker with no caption.
    public static TgMessage WithoutText(int id) => new(id, TestClock.Now, null, null, 0, IsService: false);

    public static IReadOnlyList<TgMessage> Many(int count, int length = 100) =>
        Enumerable.Range(1, count).Select(i => Text(i, new string('x', length))).ToList();
}
