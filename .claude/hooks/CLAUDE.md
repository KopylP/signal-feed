# .claude/hooks: what the agent may and may not do

PreToolUse hooks registered in `.claude/settings.json`. Each one turns a "never" or "only when the owner says so" from the skills into a check:
`deny` (exit 2) blocks the call and tells Claude why; `ask` makes the user confirm it. A deny always wins over an ask.

| Hook | On | Enforces |
|---|---|---|
| `git-workflow-guard.sh` | Bash | `sdlc`, `ship`: no force push, no push to another branch, no tags, no `--no-verify`, `git add -f/-A/.`, `commit -a`, no amend after push, no `git config` changes, no model name in a commit; ask before a commit on or a push to main |
| `github-guard.sh` | Bash | `sdlc`, `ship`: no releases or tags by hand, no approving, no GitHub Variables or Secrets; ask before opening or merging a PR and before running a workflow (`gh` and `gh api`) |
| `azure-guard.sh` | Bash | `check-before-pr`, `triage-deploy-failure`, `infra/CLAUDE.md`: Terraform only `fmt`, `validate`, `init -backend=false`; no secret values or storage keys; ask before an `az` command that changes Azure |
| `forbidden-files-guard.sh` | `git commit` | root `CLAUDE.md`: secrets, state and local settings are never committed |
| `changelog-guard.sh` | `git commit` | `write-changelog`: the staged `CHANGELOG.md` passes `validate.sh`; code changes (`src/`, `prompts/`, `infra/`, `Directory.Packages.props`) add a section or carry a `No-changelog: <reason>` trailer |
| `format-guard.sh` | `git commit` | `.editorconfig`, `terraform fmt`: staged `.cs` and `.tf` files are formatted (skipped with a note when `dotnet` or `terraform` is missing) |
| `adr-guard.sh` | Edit, Write | `write-adr`: the Decision of an accepted or superseded ADR is never rewritten |

## Rules

- Scripts are bash, portable to macOS and Git Bash: POSIX awk, no gawk extensions, no `sed -i` without a suffix. `python3` only reads and writes the hook JSON (`lib/hook.sh`).
- Every guard sources `lib/hook.sh`: `hook_field` reads the input, `simple_commands`, `git_invocations` and `invocations_of` split the command with quoted text and heredoc bodies blanked (`lib/blank-quotes.awk`), so a commit message that mentions `git push` is not a command.
- A message names the rule and its source (skill or `CLAUDE.md`) and says what to do instead.
- A guard derives from a written rule. A new "never" in a skill or a `CLAUDE.md` that a command can break gets a guard here, a row above and cases in `tests/guards.test.sh`.
- Never bypass a guard (`--no-verify`, editing it to pass, `disableAllHooks`). When a guard is wrong, fix the guard and its test, in its own commit.
- Run `bash .claude/hooks/tests/guards.test.sh` after changing a hook (`check.sh` runs it when `.claude/` changed). Hooks load when a session starts; `/hooks` reloads them.
