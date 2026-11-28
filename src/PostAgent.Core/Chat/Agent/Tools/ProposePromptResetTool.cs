using System.ComponentModel;
using Microsoft.Extensions.AI;
using PostAgent.Shared.Ai;
using PostAgent.Shared.Settings;

namespace PostAgent.Chat.Agent.Tools;

public sealed class ProposePromptResetTool(PromptLibrary prompts) : IChatTool
{
    public AIFunction Build(ChatTurn turn) => AIFunctionFactory.Create(
        ([Description("scoring, digest, chat or profile.")] string prompt, CancellationToken ct) => RunAsync(turn.Plan, prompt, ct),
        new AIFunctionFactoryOptions { Name = "propose_prompt_reset", Description = "Plan to put an editable prompt text back to its shipped default." });

    private Task<string> RunAsync(ProposalPlan plan, string prompt, CancellationToken ct) =>
        prompts.Find(prompt) is { } found
            ? plan.AddAsync(new SettingChange(SettingChangeKind.ResetPrompt, found.Id), ct)
            : Task.FromResult("Unknown prompt. Use scoring, digest, chat or profile.");
}
