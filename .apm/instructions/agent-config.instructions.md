---
description: "Rules for the agent configuration that APM deploys: skills, hooks, instructions"
applyTo: ".apm/**"
---

# .apm: the agent configuration (APM)

APM 0.40 (ADR-0028) builds what Claude Code reads from the sources here: `skills/` (to `.claude/skills/`), `hooks/` (scripts to
`.claude/hooks/signal-feed/`, `hooks/guards.json` into `.claude/settings.json`) and `instructions/` (to the `AGENTS.md` of each
folder, which a generated `CLAUDE.md` imports). `apm.yml` declares the package and its dependencies; `apm.lock.yaml` records what was written.

## Sources and generated files

- Edit only the sources. The generated files are committed (a fresh clone and a cloud session need no APM) and never edited by hand (`generated-files-guard.sh`).
- After a change run `bash .githooks/apm-sync.sh` (`apm compile`, then `apm install`; compile first, or install keeps an instruction in `.claude/rules/`), and commit the sources with what it generated.
- Enable the git hooks once per clone: `git config core.hooksPath .githooks`. `pre-commit` regenerates and stages the output, `post-merge` and `post-checkout` regenerate it when the sources changed.
- An instruction is `instructions/<name>.instructions.md` with `description` (quoted) and `applyTo: "<folder>/**"`; `"**"` is the project instruction in the root `AGENTS.md`. A new folder with rules gets one here.
- External skills are dependencies in `apm.yml`, pinned to a tag: the `obra/superpowers` skills, one entry per skill folder (`path: skills/<name>`), because the whole repository brings hooks for other harnesses (ADR-0029). APM deploys them to `.claude/skills/` next to ours; they are committed like the rest.
- Install the APM version `apm.lock.yaml` names (`pip install apm-cli==<version>`); another version can render the files differently. `apm audit --ci --no-policy` checks for drift.

## Hooks

Each guard turns a "never" or "only when the owner says so" from the skills into a check:
`deny` (exit 2) blocks the call and tells Claude why; `ask` makes the user confirm it. A deny always wins over an ask.

| Hook | On | Enforces |
|---|---|---|
| `git-workflow-guard.sh` | Bash | `sdlc`, `ship`: no force push, no push to another branch, no tags, no `--no-verify`, `git add -f/-A/.`, `commit -a`, no amend after push, no `git config` changes, no model name in a commit; ask before a commit on or a push to main |
| `github-guard.sh` | Bash | `sdlc`, `ship`: no releases or tags by hand, no approving, no GitHub Variables or Secrets; ask before opening or merging a PR and before running a workflow (`gh` and `gh api`) |
| `azure-guard.sh` | Bash | `check-before-pr`, `triage-deploy-failure`, `infra/AGENTS.md`: Terraform only `fmt`, `validate`, `init -backend=false`; no secret values or storage keys; ask before an `az` command that changes Azure |
| `commit-message-guard.sh` | `git commit` | `sdlc` Commit: an English, imperative subject up to 72 characters with no trailing period that names what changed, and a blank line before the body |
| `forbidden-files-guard.sh` | `git commit` | root `AGENTS.md`: secrets, state and local settings are never committed |
| `apm-sync-guard.sh` | `git commit` | ADR-0028: the generated files of a commit that touches APM match `.apm/` (`apm audit`); skipped when the git hooks are enabled |
| `personal-data-guard.sh` | `git commit` | `check-before-pr` question 5: no phone, email or chat id in added lines (placeholders like `1234567` and `example.com` pass) |
| `language-guard.sh` | `git commit` | root `AGENTS.md` Language: no Cyrillic in added lines outside quotes (`«»`, `""`, backticks, a Markdown `**label**`) and C# string literals (`lib/english-only.awk`) |
| `package-version-guard.sh` | `git commit` | root `AGENTS.md`, `tools/AGENTS.md`: no `Version=` on a `PackageReference` and no `#:package Name@version`; versions live in `Directory.Packages.props` |
| `instructions-size-guard.sh` | `git commit` | root `AGENTS.md`: a staged instruction is at most 70 lines ("about 60") |
| `test-guard.sh` | `git commit` | `sdlc` Build test first: a change in `src/**/*.cs` comes with a change in `tests/`, or a `No-test: <reason>` trailer |
| `docs-sync-guard.sh` | `git commit` | `sdlc` Document and the folder instructions: an App Setting, a Terraform variable, a function, a queue trigger, an ADR or a feature folder comes with the files that describe it, or a `No-docs: <reason>` trailer |
| `changelog-guard.sh` | `git commit` | `write-changelog`: the staged `CHANGELOG.md` passes `validate.sh`; code changes (`src/`, `prompts/`, `infra/`, `Directory.Packages.props`) add a section or carry a `No-changelog: <reason>` trailer |
| `format-guard.sh` | `git commit` | `.editorconfig`, `terraform fmt`: staged `.cs` and `.tf` files are formatted (skipped with a note when `dotnet` or `terraform` is missing) |
| `verification-guard.sh` | `git commit`, `git push` | `sdlc` Verify and Gate: committed code passed `dotnet test`; a pushed branch that changes code or infra passed `check.sh` on exactly that tree (a note instead when `dotnet` is missing) |
| `deploy-order-guard.sh` | `gh pr create` | `ship` Before merging, step 2: no pull request with a required App Setting, secret or variable together with the code that needs it |
| `pr-description-guard.sh` | `gh pr create` | `sdlc` Pull request, `write-changelog`: the title is an imperative release note with no ticket number; the description names each new `Setup required` step, or says "no changelog" when code changed without a section |
| `verification-recorder.sh` | PostToolUse Bash | records the tree a passing `dotnet test` or `check.sh` ran on (`.git/claude-sdlc/`), for the two verification hooks |
| `verification-stop.sh` | Stop | root `AGENTS.md`: Claude does not finish while changed code has not passed the tests (asks once) |
| `orient-guard.sh` | Edit, Write | `sdlc` Orient: the folder `AGENTS.md` (or its `CLAUDE.md`) nearest to the file, below the root, was read in this session, and before a `.cs` file `docs/developer-guide/code-conventions.md` too. Only a read counts (a tool call with the absolute path or Claude Code loading the file), once a session |
| `generated-files-guard.sh` | Edit, Write | ADR-0028: a file APM generates is not edited; the message names its source in `.apm/` |
| `adr-guard.sh` | Edit, Write | `write-adr`: the Decision of an accepted or superseded ADR is never rewritten |

## Hook rules

- Scripts are bash, portable to macOS and Git Bash: POSIX awk, no gawk extensions, no `sed -i` without a suffix. `python3` only reads and writes the hook JSON (`lib/hook.sh`).
- A hook runs from `.claude/hooks/signal-feed/`: find the project with `$CLAUDE_PROJECT_DIR` or git, never by a path relative to the script.
- Every hook sources `lib/hook.sh` (and `lib/verification.sh` for the fingerprints of verified trees): `hook_field` reads the input, `simple_commands`, `git_invocations` and `invocations_of` split the command with quoted text and heredoc bodies blanked (`lib/blank-quotes.awk`), so a commit message that mentions `git push` is not a command;
  `commit_message` and `option_values` read an option's text with the quoting removed (`lib/option-value.awk`).
- A message names the rule and its source (skill, instruction or ADR) and says what to do instead.
- A guard derives from a written rule. A new "never" in a skill or an instruction that a command can break gets a guard in `hooks/guards.json`, a row above and cases in `tests/guards.test.sh`.
- Never bypass a guard (`--no-verify`, editing it to pass, `disableAllHooks`). When a guard is wrong, fix the guard and its test, in its own commit.
- Run `bash .apm/tests/guards.test.sh` after changing a hook (`check.sh` runs it when the agent configuration changed). Hooks load when a session starts; `/hooks` reloads them.
