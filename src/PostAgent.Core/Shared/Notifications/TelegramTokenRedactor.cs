using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenTelemetry;

namespace PostAgent.Shared.Notifications;

// The bot token is part of every Bot API path (/bot{token}/sendMessage, /file/bot{token}/...), and the HTTP client span records the URL.
// This processor replaces the token with *** when a span ends; the Azure Monitor exporter joins the pipeline at host start, after every
// registered processor, so it only ever sees the redacted span.
public sealed partial class TelegramTokenRedactor : BaseProcessor<Activity>
{
    public override void OnEnd(Activity data)
    {
        data.DisplayName = Redact(data.DisplayName);

        // ToList: the loop changes the tags it reads.
        foreach (var (key, value) in data.TagObjects.ToList())
        {
            if (value is string text && BotPath().IsMatch(text))
            {
                data.SetTag(key, Redact(text));
            }
        }
    }

    private static string Redact(string text) => BotPath().Replace(text, "/bot***/");

    [GeneratedRegex("/bot[^/]+/")]
    private static partial Regex BotPath();
}
