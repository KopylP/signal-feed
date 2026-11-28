using System.Text.RegularExpressions;

namespace PostAgent.Shared.Settings;

// The words one line lost and gained against another, so a small wording change reads in place instead of as two whole lines.
public static partial class WordDiff
{
    public enum Mark
    {
        Same,
        Removed,
        Added,
    }

    // Two lines of a prompt have at most a few hundred words; above this table size the lines are not aligned word by word.
    private const int MaxCells = 250_000;

    [GeneratedRegex(@"\s+|[^\s]+")]
    private static partial Regex Token();

    // Null when the lines are too long to align. Runs of the same mark are joined, spaces included.
    public static IReadOnlyList<(Mark Mark, string Text)>? Compare(string before, string after)
    {
        var a = Token().Matches(before).Select(m => m.Value).ToArray();
        var b = Token().Matches(after).Select(m => m.Value).ToArray();
        if ((long)(a.Length + 1) * (b.Length + 1) > MaxCells)
        {
            return null;
        }

        // common[i, j]: how many tokens the tails a[i..] and b[j..] share in order.
        var common = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                common[i, j] = a[i] == b[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            }
        }

        var result = new List<(Mark Mark, string Text)>();
        void Add(Mark mark, string token)
        {
            if (result.Count > 0 && result[^1].Mark == mark)
            {
                result[^1] = (mark, result[^1].Text + token);
            }
            else
            {
                result.Add((mark, token));
            }
        }

        int x = 0, y = 0;
        while (x < a.Length || y < b.Length)
        {
            if (x < a.Length && y < b.Length && a[x] == b[y])
            {
                Add(Mark.Same, a[x++]);
                y++;
            }
            else if (y == b.Length || (x < a.Length && common[x + 1, y] >= common[x, y + 1]))
            {
                Add(Mark.Removed, a[x++]);
            }
            else
            {
                Add(Mark.Added, b[y++]);
            }
        }

        return result;
    }

    // The share of both lines that stayed, from 0 (nothing in common) to 1 (equal), counting the words but not the spaces.
    public static double Kept(IReadOnlyList<(Mark Mark, string Text)> changes)
    {
        static int Letters(string text) => text.Count(c => !char.IsWhiteSpace(c));
        var same = changes.Where(c => c.Mark == Mark.Same).Sum(c => Letters(c.Text));
        var total = changes.Sum(c => c.Mark == Mark.Same ? 2 * Letters(c.Text) : Letters(c.Text));
        return total == 0 ? 1 : 2.0 * same / total;
    }
}
