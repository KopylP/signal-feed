using System.ComponentModel;
using Microsoft.Extensions.AI;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Settings;

namespace PostAgent.Chat.Agent.Tools;

public sealed class ProposePromptRewriteTool(PromptLibrary prompts) : IChatTool
{
    public AIFunction Build(ChatTurn turn) => AIFunctionFactory.Create(
        (
            [Description("scoring, digest, chat or profile.")] string prompt,
            [Description("The complete new text.")] string new_text,
            CancellationToken ct) => RunAsync(turn.Plan, prompt, new_text, ct),
        new AIFunctionFactoryOptions
        {
            Name = "propose_prompt_rewrite",
            Description = $"Plan to replace the whole editable text of a prompt, for a rewrite or a big cut that small edits cannot do. new_text is the complete text (up to {TextEdit.MaxText} characters); the fixed rules stay as they are. Read it with get_prompt first and keep what the reader wants to keep. The reader is shown the lines that change and applies it with a tap.",
        });

    private Task<string> RunAsync(ProposalPlan plan, string prompt, string newText, CancellationToken ct) =>
        prompts.Find(prompt) is { } found
            ? plan.AddAsync(new SettingChange(SettingChangeKind.RewritePrompt, found.Id, newText), ct)
            : Task.FromResult("Unknown prompt. Use scoring, digest, chat or profile.");
}
