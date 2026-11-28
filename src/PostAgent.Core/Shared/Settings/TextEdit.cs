namespace PostAgent.Shared.Settings;

// One reviewed edit of a text: a fragment replaced by another. The owner sees exactly this pair before it is applied,
// so the fragment must be found as it is written, once; the model never rewrites a whole text.
public static class TextEdit
{
    public const int MaxSnippet = 1500;

    // A whole editable text, so a rewrite can be as long as the longest shipped one with room to grow.
    public const int MaxText = 6000;

    // Edits and rewrites together: each one is shown to the owner as its own before and after.
    public const int MaxEditsPerPlan = 6;

    // before empty: after is added at the end. after empty: the fragment is removed.
    public static bool TryApply(string current, string? before, string? after, out string result, out string? error)
    {
        result = current;
        error = null;
        before = before?.Trim() ?? string.Empty;
        after = after?.Trim() ?? string.Empty;
        if (before.Length > MaxSnippet || after.Length > MaxSnippet)
        {
            error = $"Фрагмент задовгий (до {MaxSnippet} символів). Розбий правку на менші.";
            return false;
        }

        if (before.Length == 0)
        {
            if (after.Length == 0)
            {
                error = "Порожня правка.";
                return false;
            }

            result = current.Trim().Length == 0 ? after : current.TrimEnd() + "\n" + after;
        }
        else
        {
            var first = current.IndexOf(before, StringComparison.Ordinal);
            if (first < 0)
            {
                error = "Фрагмент не знайдено в поточному тексті. Візьми його дослівно з get_prompt.";
                return false;
            }

            if (current.IndexOf(before, first + 1, StringComparison.Ordinal) >= 0)
            {
                error = "Фрагмент зустрічається кілька разів. Візьми довший, щоб він був унікальним.";
                return false;
            }

            result = (current[..first] + after + current[(first + before.Length)..]).Trim();
        }

        if (result.Length > MaxText)
        {
            error = $"Текст після правки задовгий (до {MaxText} символів).";
            result = current;
            return false;
        }

        return true;
    }

    // An editable text as it is stored and compared: LF line ends, no leading or trailing blank space.
    public static string Normalize(string? text) => (text ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();

    // An editable text is never empty (reset it instead) and never carries the labels get_prompt wraps around the parts of a prompt,
    // nor a line that names the contract ("## Fixed rules", "Fixed rules" over "===", "**Fixed rules**"), so neither the agent nor the model is misled about where the fixed rules begin.
    public static string? CheckText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "Текст промпта не може бути порожнім. Скинь його до стандартного.";
        }

        var labels = new[] { "[editable text", "[end of editable text", "[fixed rules" };
        var lines = text.Split('\n', '\r', '\u2028', '\u2029', '\u0085');
        if (labels.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase)) || lines.Any(NamesTheContract))
        {
            return "У тексті промпта не можна використовувати службові позначки get_prompt чи заголовок фіксованих правил.";
        }

        return null;
    }

    // The words of a line without Markdown marks and with any kind of space collapsed.
    private static bool NamesTheContract(string line)
    {
        var words = new string(line.Select(c => char.IsLetter(c) ? char.ToLowerInvariant(c) : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words) == "fixed rules";
    }
}
