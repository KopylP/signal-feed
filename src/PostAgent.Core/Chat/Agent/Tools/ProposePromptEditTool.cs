using System.ComponentModel;
using Microsoft.Extensions.AI;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Settings;

namespace PostAgent.Chat.Agent.Tools;

public sealed class ProposePromptEditTool(PromptLibrary prompts) : IChatTool
{
    public AIFunction Build(ChatTurn turn) => AIFunctionFactory.Create(
        (
            [Description("scoring, digest, chat or profile.")] string prompt,
            [Description("The fragment to replace, copied exactly.")] string old_text,
            [Description("The new text.")] string new_text,
            CancellationToken ct) => RunAsync(turn.Plan, prompt, old_text, new_text, ct),
        new AIFunctionFactoryOptions
        {
            Name = "propose_prompt_edit",
            Description = $"Plan to replace one fragment of an editable prompt text with another. old_text must be copied exactly from the editable text (get_prompt) and appear once; empty old_text adds new_text at the end; empty new_text removes the fragment. At most {TextEdit.MaxSnippet} characters each.",
        });

    private Task<string> RunAsync(ProposalPlan plan, string prompt, string oldText, string newText, CancellationToken ct) =>
        prompts.Find(prompt) is { } found
            ? plan.AddAsync(new SettingChange(SettingChangeKind.EditPrompt, found.Id, newText, oldText), ct)
            : Task.FromResult("Unknown prompt. Use scoring, digest, chat or profile.");
}
