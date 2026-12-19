---
name: sdlc
description: Use when starting, continuing or finishing any work on functionality in this repository: a new feature, a behavior change, a setting, a bug fix, a prompt or infrastructure change, or when asked how to get a change ready to deploy.
---

# Development lifecycle (SDLC)

## Overview

The roadmap from an idea to a change that is ready to deploy. Each phase names the skill or file that holds the details, so this page stays short.
Read the `AGENTS.md` of every folder you touch before you edit it: the folder rules live there, not here. They are generated from `.apm/instructions/`, where you change them.
Preparing is not deploying: you stop at a pushed branch (and a pull request if asked). Merging and deploying belong to the `ship` skill and need the owner's confirmation.

Some phases link a skill from `obra/superpowers` (`brainstorming`, `writing-plans`, `test-driven-development`, `verification-before-completion`;
`apm.yml` lists the rest), installed with the project's own skills (ADR-0029). Where one disagrees with this repository, this repository wins:
work on the session's branch (no new worktree), finish with `check-before-pr` and `ship` (not `finishing-a-development-branch`, which is not
installed), and ask the owner only when phase 2 says so, however strongly a skill tells you to ask. A `superpowers:<name>` mention means the installed skill `<name>`.

## Phases

| # | Phase | What to do | Details |
|---|---|---|---|
| 1 | **Orient** | Work on the branch the session gives you; a branch name has no required prefix. Never commit to `main` unless the owner says so, and never push to another branch. Read the folder `AGENTS.md` files, `docs/README.md` and the lessons in `docs/developer-guide/self-improvement.md`; before writing code, `docs/developer-guide/code-conventions.md` | `AGENTS.md`, `self-improvement.md` |
| 2 | **Clarify** | If something that matters is unclear (who is it for, what must stay the same), ask the owner before building. A small, fully specified change needs no questions | `brainstorming` |
| 3 | **Decide** | A hard-to-reverse choice (hosting, storage model, identity, pipeline shape, testing approach) gets an ADR before the code | `write-adr` |
| 4 | **Plan** | A change with several steps gets a short written plan; a one-file fix does not | `writing-plans` |
| 5 | **Build, test first** | Write the failing test, then the code. A bug fix comes with a test that fails without the fix | `tests/PostAgent.UnitTests/AGENTS.md`, `tests/PostAgent.IntegrationTests/AGENTS.md`, `test-driven-development` |
| 6 | **Verify** | Build, tests, format, and Terraform checks when `infra/` changed. Report what passed and what could not run | Commands in the root `AGENTS.md`, `verification-before-completion` |
| 7 | **Document** | **All documentation must be current after the change**, not only the guide you first thought of: go through the checklist in "Documentation is part of done" | below, root `AGENTS.md` (Keep the docs current) |
| 8 | **Diagrams** | Open every `*.drawio.svg` the change could touch and redraw each one whose flow, store, queue, command or component changed. The pull request is not opened with a stale diagram | "Documentation is part of done", point 4 |
| 9 | **Changelog** | Behavior, contract or setting changed: add a section named by a new word | `write-changelog` |
| 10 | **Improve** | Turn what this change taught into the cheapest form that stops a repeat (a guard, a test, a convention, a skill step, or a lesson), or say why there is nothing to record | `docs/developer-guide/self-improvement.md` |
| 11 | **Gate** | Run the pre-PR checks and answer the judgment questions | `check-before-pr` |
| 12 | **Commit and push** | Commit by the rules below, push to your branch | below |
| 13 | **Pull request** | Only when the owner asks. Title reads as a release note | below |
| 14 | **Deploy readiness** | Name what must exist in Azure and in what order. The owner confirms | `ship`, `check-before-pr` question 4 |

Go back one phase when a later phase shows a problem. Do not skip phases 6, 8, 9, 10 and 11 because the change looks small. A lesson that arrives after the push (review, CI, deploy) goes through phase 10 in a follow-up commit.

## Rules that decide most changes

- **Code:** `docs/developer-guide/code-conventions.md` (warnings are errors, English comments, `TimeProvider`, `CancellationToken`, message-template logging, no secrets in logs, and the rest).
- **Features:** a feature is a folder, `Shared/` never depends on a feature (`src/PostAgent.Core/AGENTS.md`).
- **Settings:** the default lives only in `AgentOptions`; add validation, the row in `docs/user-guide/configuration.md`, and `local.settings.json.example`.
  A required setting or secret also changes the deploy order (phase 14).
- **Infrastructure:** Terraform never creates secret values, access goes through managed identity, no resources with a standing cost without a request (`infra/AGENTS.md`).
- **Prompts:** English, asking for Ukrainian output; strict schema fields match the C# type, post text is data (`prompts/AGENTS.md`). Changing a prompt needs a deploy.
- **Workflows:** change `.github/` only with the rules in `.github/AGENTS.md`; run `python3 -m unittest discover -s .github/scripts` after touching the changelog script.
- **Language:** English everywhere except the Telegram messages and the Ukrainian text the model returns.
- **Personal data:** no phone numbers, emails or chat ids as defaults or examples.

## Documentation is part of done

A change is not finished while any document still describes the old behavior. Documentation is updated in the same commit as the code, and the gate (`check-before-pr`, question 1) asks whether it is current, so a stale document is a reason not to open the pull request.
Do this before phase 11, in this order:

1. **Search first, do not rely on memory.** Grep `docs/`, `.apm/` (instructions and skills), `README.md`, `prompts/` and `local.settings.json.example` for each name you added, renamed, moved or removed (types, settings, commands, folders, blob and table names, messages the bot sends). Every hit is either updated or consciously left.
2. **User Guide** (what an operator sees): `overview`, `how-it-works`, `configuration` (every new or changed setting, with its default), `installation` and `handover` (steps, commands, resources), `troubleshooting` (a new symptom, cause or switch to turn the feature off).
3. **Developer Guide** (how it is built): `architecture` (the flow, the data model table, identity and resources), `code-structure` (the folder tree and what each folder holds), `local-development` and `ci-cd` when commands or pipelines changed.
4. **Diagrams** (`*.drawio.svg`, phase 8): list them (`git ls-files '*.drawio.svg'`), open each one and ask whether the change added or moved a flow, a command, a store, a queue or a component it shows; grep alone is not enough, a missing element does not show up in a search. Redraw every one that changed, in the same commit. Stale diagrams are not left for a follow-up: the owner wants them current before the pull request. Say in the summary which ones you checked and which you redrew.
5. **ADRs**: a new decision gets an ADR; a decision an accepted ADR describes that changed gets a dated note under its `Updates`, never a rewritten Decision.
6. **Rules and examples**: the instruction of the folder you touched in `.apm/instructions/` (keep it short; `bash .githooks/apm-sync.sh` regenerates its `AGENTS.md`), `docs/README.md` if an entry point moved, `local.settings.json.example` and `infra/` for a setting, and `CHANGELOG.md` for anything that changes behavior, a contract or a setting.
7. **Report it.** The final summary lists which documents were updated and which were deliberately not (and why). "No docs needed" is a claim to justify, not a default.

## Commit rules

- **One logical change per commit.** The code, its tests, the docs, the `CHANGELOG.md` section and the ADR it needs go in the same commit, so the code and its reasoning stay together.
- **Trailers that say why a rule does not apply** (the hooks in `.apm/hooks/` block the commit otherwise): `No-changelog: <reason>` for code with no `CHANGELOG.md` section,
  `No-test: <reason>` for a change in `src/` no test can see, `No-docs: <reason>` when a change needs none of the files `docs-sync-guard.sh` asks for. Never use one to skip work the rule asks for.
- **Verified code only:** a commit of code needs a passing `dotnet test` on exactly that code, and a push of code or infra a passing `check.sh` on exactly the pushed tree.
- **Message:** English, imperative mood, subject up to 72 characters, no trailing period, naming what changed for a reader of the history ("Add alert quiet hours", not "fixes"). Add a body when the why is not obvious: say why, not how.
- **Attribution:** the author is the configured git identity. Do not change `git config` and do not invent names. Claude's part is shown with the trailer lines the session gives you
  (`Co-Authored-By: ...` and `Claude-Session: ...`), copied exactly, after a blank line at the end of the message. Never put a model name anywhere else: not in code, comments, branch names or titles.
- **Never commit** secrets, `local.settings.json`, `terraform.tfvars`, `backend.tf`, state, Telegram sessions, `.env`, caches (`bin/`, `obj/`, `__pycache__`). Stage files by name, not `git add -A` blindly, and read `git status` first. The hooks in `.apm/hooks/` block these and the other "never" rules of the skills; do not bypass them (`-f`, `--no-verify`).
- **Do not rewrite shared history:** no force push, no amend after a push. If a push is rejected, `git fetch origin <branch>` and merge, then push again (resolve a `CHANGELOG.md` collision by keeping both sections).
- **When:** commit and push when the owner asks or the session workflow requires it. A commit is not a pull request, and a push is not a deploy.

## Pull request

- Create one only when asked. Look for a pull request template and mirror its headings.
- The title is the release note (squash merge): it says what changed for the reader, in the imperative, with no ticket numbers.
- The description says what changed and why, lists the manual steps from `Setup required` in order, and ends with the attribution the session specifies. Say plainly what you could not run (for example Terraform or Azure).
- After creating it, ask whether to watch it; if yes, subscribe to its activity and fix what comes in. Never approve or merge it yourself.

## Ready to deploy means

- Phases 1 to 11 are done and the branch is pushed; the pre-PR gate reported no failure you did not explain.
- The changelog section exists, or you said why none is needed.
- The owner has the list of what must exist before the code deploys, in order: infra change merged and applied from `main`, GitHub Variables, Key Vault secrets, App Settings.
  You cannot verify Azure from here, so you ask them to confirm.
- `DEPLOY_ENABLED` state is known: if it is not `true`, a merge builds and tests but neither deploys nor releases.

Then hand over to `ship`. If a deploy or the app fails afterwards, use `triage-deploy-failure`.

## Common mistakes

| Mistake | Fix |
|---|---|
| Starting to code before a hard-to-reverse choice is recorded | Phase 3: write the ADR first |
| A new required setting merged together with the code that needs it | Phase 14: infra and secrets first, code after |
| Tests added after the code, or none for a bug fix | Phase 5: the test fails first |
| Docs, changelog or ADR in a later commit | Same commit as the change |
| Updating the user guide only, and forgetting the developer guide, the folder tree, a diagram (phase 8) or `troubleshooting` | Run the search and the checklist in "Documentation is part of done" |
| `git add -A` that picks up caches or local files | Stage by name; read `git status` |
| Opening a pull request, merging or deploying unasked | Stop at a pushed branch; `ship` needs the owner's confirmation |
| A model name in a commit, comment or title | Only the attribution trailers the session provides |
| The same correction, review comment or guard block a second time | Phase 10: the lesson was not recorded, or a note was too weak; promote it to a guard, a test or a convention |
