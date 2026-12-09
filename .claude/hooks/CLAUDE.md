# .claude/hooks: what the agent may and may not do

Hooks registered in `.claude/settings.json`. Each one turns a "never" or "only when the owner says so" from the skills into a check:
`deny` (exit 2) blocks the call and tells Claude why; `ask` makes the user confirm it. A deny always wins over an ask.

| Hook | On | Enforces |
|---|---|---|
| `git-workflow-guard.sh` | Bash | `sdlc`, `ship`: no force push, no push to another branch, no tags, no `--no-verify`, `git add -f/-A/.`, `commit -a`, no amend after push, no `git config` changes, no model name in a commit; ask before a commit on or a push to main |
| `github-guard.sh` | Bash | `sdlc`, `ship`: no releases or tags by hand, no approving, no GitHub Variables or Secrets; ask before opening or merging a PR and before running a workflow (`gh` and `gh api`) |
| `azure-guard.sh` | Bash | `check-before-pr`, `triage-deploy-failure`, `infra/CLAUDE.md`: Terraform only `fmt`, `validate`, `init -backend=false`; no secret values or storage keys; ask before an `az` command that changes Azure |
| `commit-message-guard.sh` | `git commit` | `sdlc` Commit: an English, imperative subject up to 72 characters with no trailing period that names what changed, and a blank line before the body |
| `forbidden-files-guard.sh` | `git commit` | root `CLAUDE.md`: secrets, state and local settings are never committed |
| `personal-data-guard.sh` | `git commit` | `check-before-pr` question 5: no phone, email or chat id in added lines (placeholders like `1234567` and `example.com` pass) |
| `language-guard.sh` | `git commit` | root `CLAUDE.md` Language: no Cyrillic in added lines outside quotes (`«»`, `""`, backticks, a Markdown `**label**`) and C# string literals (`lib/english-only.awk`) |
| `package-version-guard.sh` | `git commit` | root `CLAUDE.md`, `tools/CLAUDE.md`: no `Version=` on a `PackageReference` and no `#:package Name@version`; versions live in `Directory.Packages.props` |
| `claude-md-size-guard.sh` | `git commit` | root `CLAUDE.md`: a staged `CLAUDE.md` is at most 70 lines ("about 60") |
| `test-guard.sh` | `git commit` | `sdlc` Build test first: a change in `src/**/*.cs` comes with a change in `tests/`, or a `No-test: <reason>` trailer |
| `docs-sync-guard.sh` | `git commit` | `sdlc` Document and the folder `CLAUDE.md` files: an App Setting, a Terraform variable, a function, a queue trigger, an ADR or a feature folder comes with the files that describe it, or a `No-docs: <reason>` trailer |
| `changelog-guard.sh` | `git commit` | `write-changelog`: the staged `CHANGELOG.md` passes `validate.sh`; code changes (`src/`, `prompts/`, `infra/`, `Directory.Packages.props`) add a section or carry a `No-changelog: <reason>` trailer |
| `format-guard.sh` | `git commit` | `.editorconfig`, `terraform fmt`: staged `.cs` and `.tf` files are formatted (skipped with a note when `dotnet` or `terraform` is missing) |
| `verification-guard.sh` | `git commit`, `git push` | `sdlc` Verify and Gate: committed code passed `dotnet test`; a pushed branch that changes code or infra passed `check.sh` on exactly that tree (a note instead when `dotnet` is missing) |
| `deploy-order-guard.sh` | `gh pr create` | `ship` Before merging, step 2: no pull request with a required App Setting, secret or variable together with the code that needs it |
| `pr-description-guard.sh` | `gh pr create` | `sdlc` Pull request, `write-changelog`: the title is an imperative release note with no ticket number; the description names each new `Setup required` step, or says "no changelog" when code changed without a section |
| `verification-recorder.sh` | PostToolUse Bash | records the tree a passing `dotnet test` or `check.sh` ran on (`.git/claude-sdlc/`), for the two verification hooks |
| `verification-stop.sh` | Stop | root `CLAUDE.md`: Claude does not finish while changed code has not passed the tests (asks once) |
| `orient-guard.sh` | Edit, Write | `sdlc` Orient: the folder `CLAUDE.md` nearest to the file (below the root) was read in this session (looked up in the transcript) |
| `adr-guard.sh` | Edit, Write | `write-adr`: the Decision of an accepted or superseded ADR is never rewritten |

## Rules

- Scripts are bash, portable to macOS and Git Bash: POSIX awk, no gawk extensions, no `sed -i` without a suffix. `python3` only reads and writes the hook JSON (`lib/hook.sh`).
- Every hook sources `lib/hook.sh` (and `lib/verification.sh` for the fingerprints of verified trees): `hook_field` reads the input, `simple_commands`, `git_invocations` and `invocations_of` split the command with quoted text and heredoc bodies blanked (`lib/blank-quotes.awk`), so a commit message that mentions `git push` is not a command;
  `commit_message` and `option_values` read an option's text with the quoting removed (`lib/option-value.awk`).
- A message names the rule and its source (skill or `CLAUDE.md`) and says what to do instead.
- A guard derives from a written rule. A new "never" in a skill or a `CLAUDE.md` that a command can break gets a guard here, a row above and cases in `tests/guards.test.sh`.
- Never bypass a guard (`--no-verify`, editing it to pass, `disableAllHooks`). When a guard is wrong, fix the guard and its test, in its own commit.
- Run `bash .claude/hooks/tests/guards.test.sh` after changing a hook (`check.sh` runs it when `.claude/` changed). Hooks load when a session starts; `/hooks` reloads them.
