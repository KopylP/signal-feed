using System.ComponentModel;
using Microsoft.Extensions.AI;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Settings;

namespace PostAgent.Chat.Agent.Tools;

public sealed class GetPromptTool(PromptLibrary prompts, IOverridesStore overrides) : IChatTool
{
    public AIFunction Build(ChatTurn turn) => AIFunctionFactory.Create(
        ([Description("scoring, digest, chat or profile.")] string name, CancellationToken ct) => RunAsync(name, ct),
        new AIFunctionFactoryOptions
        {
            Name = "get_prompt",
            Description = "Show a prompt of the agent as it is now. name is scoring (how posts are scored), digest (the daily digest), chat (this conversation) or profile (what the reader does, shared by scoring and digest). The parts marked as editable texts can be changed as a whole; the fixed rules cannot.",
        });

    private async Task<string> RunAsync(string name, CancellationToken ct)
    {
        var key = name.Trim().ToLowerInvariant();
        var texts = (await overrides.LoadAsync(ct))?.Value.PromptTexts;
        if (key == PromptLibrary.Profile)
        {
            return $"[editable text {key}]\n{prompts.Text(key, texts).Trim()}\n[end of editable text {key}]\nUsed by the scoring and digest prompts, under the heading \"My work\".";
        }

        return prompts.Has(key)
            ? prompts.Describe(key, texts)
            : "Unknown prompt. Use one of: " + string.Join(", ", PromptLibrary.Names.Append(PromptLibrary.Profile));
    }
}
