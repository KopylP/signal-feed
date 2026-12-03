using System.Text.Json;
using System.Text.Json.Serialization;

namespace PostAgent.Alerts;

// A decided alert on its way to AlertSenderFunction (queue to-alert): the sender formats and sends it, it does not choose again.
public sealed record AlertRequest(AlertKind Kind, List<AlertedPost> Posts)
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    public string ToMessage() => JsonSerializer.Serialize(this, Json);

    // Null for anything that is not a complete request: such a message can never succeed, so it must not be retried.
    public static AlertRequest? Parse(string message)
    {
        try
        {
            var request = JsonSerializer.Deserialize<AlertRequest>(message, Json);
            return request is { Posts.Count: > 0 } && Enum.IsDefined(request.Kind) ? request : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
