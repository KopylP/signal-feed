using System.Text;
using PostAgent.Shared.Notifications;

namespace PostAgent.Shared.Settings;

// A text change as Telegram HTML lines for the owner to review: removed text struck through, added text in bold.
// A line that was only reworded is one line with the changed words marked; any other line is shown whole, removed (🔴) or added (🟢).
public static class TextDiffHtml
{
    public const string Legend = "<s>закреслене</s> буде видалено, <b>жирне</b> додано";

    // A reworded line keeps at least this share of its words; below it the old and new lines are shown whole.
    private const double MinKept = 0.5;

    // Under Telegram's 4096 per message: a longer line is cut into pieces, each a line of its own, so no tag is split.
    private const int MaxLineChars = 600;

    public static IEnumerable<string> Lines(IReadOnlyList<(LineDiff.Mark Mark, string Line)> changes)
    {
        var i = 0;
        while (i < changes.Count)
        {
            switch (changes[i].Mark)
            {
                case LineDiff.Mark.Gap:
                    yield return "…";
                    i++;
                    continue;
                case LineDiff.Mark.Same:
                    yield return TelegramHtml.Escape(changes[i++].Line);
                    continue;
            }

            // A run of removed lines and the added lines right after it: the lines that replaced them.
            var removed = new List<string>();
            var added = new List<string>();
            while (i < changes.Count && changes[i].Mark == LineDiff.Mark.Removed)
            {
                removed.Add(changes[i++].Line);
            }

            while (i < changes.Count && changes[i].Mark == LineDiff.Mark.Added)
            {
                added.Add(changes[i++].Line);
            }

            foreach (var line in Run(removed, added))
            {
                yield return line;
            }
        }
    }

    // Each removed line takes the closest added line not taken yet; added lines it skips over come before it, so the order of the new text holds.
    private static IEnumerable<string> Run(List<string> removed, List<string> added)
    {
        var next = 0;
        foreach (var before in removed)
        {
            var best = -1;
            IReadOnlyList<(WordDiff.Mark Mark, string Text)>? bestWords = null;
            var bestKept = MinKept;
            for (var j = next; j < added.Count; j++)
            {
                if (Reworded(before, added[j]) is { } words && WordDiff.Kept(words) is var kept && kept >= bestKept)
                {
                    (best, bestWords, bestKept) = (j, words, kept);
                    if (kept == 1)
                    {
                        break;
                    }
                }
            }

            if (best < 0 || bestWords is null)
            {
                foreach (var line in Whole(before, added: false))
                {
                    yield return line;
                }

                continue;
            }

            for (; next < best; next++)
            {
                foreach (var line in Whole(added[next], added: true))
                {
                    yield return line;
                }
            }

            next = best + 1;
            yield return InPlace(bestWords, added[best]);
        }

        for (; next < added.Count; next++)
        {
            foreach (var line in Whole(added[next], added: true))
            {
                yield return line;
            }
        }
    }

    // The word changes of two lines that can be shown as one line, or null.
    private static IReadOnlyList<(WordDiff.Mark Mark, string Text)>? Reworded(string before, string after)
    {
        if (before.Trim().Length == 0 || after.Trim().Length == 0 || WordDiff.Compare(before, after) is not { } words)
        {
            return null;
        }

        var html = words.Sum(w => TelegramHtml.Escape(w.Text).Length + 7);
        return html <= MaxLineChars * 2 ? words : null;
    }

    private static string InPlace(IReadOnlyList<(WordDiff.Mark Mark, string Text)> words, string after)
    {
        // Spaces alone cannot be seen struck through or in bold: say what changed.
        if (words.All(w => w.Mark == WordDiff.Mark.Same || w.Text.Trim().Length == 0))
        {
            return $"✏️ {TelegramHtml.Escape(after)} <i>(змінено лише пробіли)</i>";
        }

        return "✏️ " + string.Concat(words.Select(w => w.Mark switch
        {
            WordDiff.Mark.Removed => $"<s>{TelegramHtml.Escape(w.Text)}</s>",
            WordDiff.Mark.Added => $"<b>{TelegramHtml.Escape(w.Text)}</b>",
            _ => TelegramHtml.Escape(w.Text),
        }));
    }

    private static IEnumerable<string> Whole(string line, bool added)
    {
        var sign = added ? "🟢" : "🔴";
        if (line.Trim().Length == 0)
        {
            yield return line.Length == 0 ? $"{sign} <i>(порожній рядок)</i>" : $"{sign} <i>(рядок із самих пробілів)</i>";
            yield break;
        }

        foreach (var piece in Pieces(line))
        {
            var text = TelegramHtml.Escape(piece);
            yield return added ? $"{sign} <b>{text}</b>" : $"{sign} <s>{text}</s>";
        }
    }

    // Cut at MaxLineChars, never between the two halves of a character outside the basic plane (an emoji).
    private static IEnumerable<string> Pieces(string line)
    {
        var start = 0;
        while (start < line.Length)
        {
            var length = Math.Min(MaxLineChars, line.Length - start);
            if (start + length < line.Length && char.IsHighSurrogate(line[start + length - 1]))
            {
                length--;
            }

            yield return line.Substring(start, length);
            start += length;
        }
    }
}
