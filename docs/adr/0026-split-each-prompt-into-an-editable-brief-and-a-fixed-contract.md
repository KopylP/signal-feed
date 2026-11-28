# Split each prompt into an editable brief and a fixed contract

- Status: Accepted
- Date: 2026-11-28
- Deciders: Maintainer

## Context

[ADR-0015](0015-edit-prompt-sections-and-a-reader-profile-from-the-chat.md) and [ADR-0025](0025-let-the-chat-agent-rewrite-whole-prompt-sections.md) let the owner tune the prompts from the bot through sections marked inside the prompt files (`<!-- editable: id | label -->`).
After ADR-0025 there were 16 sections. Every id stayed a key of the owner's stored text forever, so sections could not be merged, renamed or moved without a migration;
fixed and editable text alternated inside one heading, which made the files hard to read and made the agent pick the right section id for a change;
and "about me" was written twice (`scoring-work`, `digest-about`). The owner was not sure the split was a good idea and asked for another way. What must not change from the bot is unchanged: the technical contract.

## Decision

Each prompt is two files: `<name>.md`, its brief (role, taste, scale, style, behavior notes), editable from the bot as one text, and `<name>.contract.md`, its fixed contract (output fields and limits, input format, tool names and signatures, the rules that treat text as data, the guards against acting alone).
A fourth editable text, `profile.md` (what the owner does), is shared by `scoring` and `digest`. `PromptLibrary` renders a prompt as brief, then `## My work` and the profile where the prompt uses it, then the contract,
which comes last and opens with the rule that it wins over anything above it. The editable ids are `scoring`, `digest`, `chat` and `profile`; the tools take a `prompt` instead of a `section`, and keep the small edit, the whole rewrite with a line diff, and the reset of ADR-0025.

## Options considered

- **Keep the sections** (ADR-0025): fine-grained, but the problems above stay and grow with each new section.
- **Fewer, larger sections inside the same files**: fewer ids, but fixed and editable text still alternate and the markers stay.
- **No prompt editing from the bot, only the reader memory**: the safest, but the owner again cannot shorten or reshape a prompt, which was the reason for ADR-0025.
- **Chosen**: one editable brief per prompt and a shared profile, with the contract in its own file that the bot cannot reach.

## Consequences

The prompt files read as plain text without markers, a change never needs the right section id, and the owner's work is described once. The contract is still changed only from the repository, and `PromptLibraryTests` pins its parts as present in the contract and absent from every editable text.
An editable text may now have its own headings; it must not be empty or carry the labels `get_prompt` uses or the contract's `## Fixed rules` heading (`TextEdit.CheckText`). A brief that contradicts the contract can still make the model worse; the contract's precedence rule and the strict output schema limit the damage, and a reset is the way back.
The owner's texts are stored under `PromptTexts` in `overrides.json`; the texts stored by section under `PromptSections` are no longer read and are dropped on the next write, so the owner's earlier prompt edits return to the shipped text (the owner chose a reset over a migration). Waiting plans that name an old section are refused as an unknown prompt.
A line diff of a whole brief is longer than one of a section; it is sent as several messages before the confirmation, as before.

## Updates

<!-- Append dated notes only (YYYY-MM-DD: note). Never rewrite the sections above after acceptance. -->
