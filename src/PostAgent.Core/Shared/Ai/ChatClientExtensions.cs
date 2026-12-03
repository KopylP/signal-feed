using Microsoft.Extensions.AI;

namespace PostAgent.Shared.Ai;

public static class ChatClientExtensions
{
    // maxOutputTokens bounds the cost of one call; hidden reasoning tokens count against it, so it stays well above the answer itself.
    public static async Task<T> AskAsync<T>(this IChatClient chat, string systemPrompt, string userMessage, int maxOutputTokens, CancellationToken ct)
    {
        var options = new ChatOptions
        {
            MaxOutputTokens = maxOutputTokens,
            AdditionalProperties = new AdditionalPropertiesDictionary { ["strict"] = true },
        };

        var response = await chat.GetResponseAsync<T>(
            [new ChatMessage(ChatRole.System, systemPrompt), new ChatMessage(ChatRole.User, userMessage)],
            options,
            cancellationToken: ct);

        // A cut-off answer is broken JSON; say why instead of failing on the parse.
        if (response.FinishReason == ChatFinishReason.Length)
        {
            throw new InvalidOperationException($"The model reached the output limit of {maxOutputTokens} tokens before it finished the answer.");
        }

        return response.Result;
    }
}
