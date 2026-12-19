#!/usr/bin/env bash
# Tests for the guard hooks and the changelog rules. Run from anywhere: bash .apm/tests/guards.test.sh
# They run the sources in .apm/hooks/; APM deploys the same scripts to .claude/hooks/signal-feed/.
# Each case feeds a hook the JSON Claude Code sends and checks the decision: deny (exit 2), ask (JSON) or allow (exit 0).
set -u

hooks="$(CDPATH='' cd -- "$(dirname -- "$0")/../hooks" && pwd)"
project="$(CDPATH='' cd -- "$hooks/../.." && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
# Cases run in pipelines (subshells), so failures are counted in a file.
failures="$work/failures"
: > "$failures"

tool_input() { python3 -c 'import json, sys; print(json.dumps({"tool_name": sys.argv[1], "tool_input": json.loads(sys.argv[2])}))' "$1" "$2"; }
bash_input() { python3 -c 'import json, sys; print(json.dumps({"tool_name": "Bash", "tool_input": {"command": sys.argv[1]}}))' "$1"; }

# expect <deny|ask|allow> <hook> <case name>, with the hook input on stdin.
expect() {
  want="$1"; hook="$2"; name="$3"
  out="$("$hooks/$hook" 2>&1)"; code=$?
  case "$code:$out" in
    2:*) got=deny ;;
    0:*'"permissionDecision": "ask"'*) got=ask ;;
    0:*) got=allow ;;
    *) got="error $code" ;;
  esac
  if [ "$got" = "$want" ]; then
    echo "ok    $hook: $name"
  else
    echo "FAIL  $hook: $name (want $want, got $got)"
    printf '%s\n' "$out" | sed 's/^/      /'
    echo "$name" >> "$failures"
  fi
}

g() { git -c user.name=test -c user.email=test@example.invalid "$@"; }

# A repository with a pushed main, a pushed feature branch `feat` and a worktree on main.
git init -q --bare "$work/origin.git"
git clone -q "$work/origin.git" "$work/repo" 2>/dev/null
cd "$work/repo" || exit 1
g checkout -q -b main
mkdir -p .claude/skills/write-changelog docs/adr src
# The guards run the deployed skill scripts, so the sources go where APM deploys them.
cp -R "$project/.apm/skills/write-changelog/scripts" .claude/skills/write-changelog/
cat > CHANGELOG.md <<'EOF'
# Changelog

## [coral] - 2026-12-03

### Fixed
- Fixed something on main that is not released yet.

## [v2026.12.01.1-amber] - 2026-12-01

### Setup required
EOF
cat > docs/adr/0001-pick-a-store.md <<'EOF'
# Pick a store

- Status: Accepted
- Date: 2026-12-01

## Context

We need a store.

## Decision

We use blobs.

## Consequences

Cheap.

## Updates
EOF
sed 's/Accepted/Proposed/' docs/adr/0001-pick-a-store.md > docs/adr/0002-draft.md
echo "class A {}" > src/A.cs
g add -A && g commit -q -m "Initial" && git push -q origin main 2>/dev/null
g checkout -q -b feat && echo "// feat" >> src/A.cs && g commit -q -am "Feat" && git push -q -u origin feat 2>/dev/null
git worktree add -q "$work/main-wt" main 2>/dev/null
git fetch -q origin

echo "== git-workflow-guard"
bash_input 'git push -u origin feat' | expect allow git-workflow-guard.sh "push the current branch"
bash_input 'git push' | expect allow git-workflow-guard.sh "push without arguments"
bash_input 'git push -u origin feat 2>&1 | tail -3 && git push origin feat > out.txt' | expect allow git-workflow-guard.sh "push with redirections"
bash_input 'git push --force origin feat' | expect deny git-workflow-guard.sh "force push"
bash_input 'git push --force-with-lease' | expect deny git-workflow-guard.sh "force with lease"
bash_input 'git push origin +feat' | expect deny git-workflow-guard.sh "force refspec"
bash_input 'git push origin other' | expect deny git-workflow-guard.sh "push another branch"
bash_input 'git push origin HEAD:main' | expect ask git-workflow-guard.sh "push to main"
bash_input 'git push --tags' | expect deny git-workflow-guard.sh "push tags"
bash_input 'git push origin main && git push --force' | expect deny git-workflow-guard.sh "a deny after an ask wins"
bash_input 'git add -A' | expect deny git-workflow-guard.sh "add everything"
bash_input 'git add .' | expect deny git-workflow-guard.sh "add the current folder"
bash_input 'git add -f local.settings.json' | expect deny git-workflow-guard.sh "add an ignored file"
bash_input 'git add src/A.cs CHANGELOG.md' | expect allow git-workflow-guard.sh "add by name"
bash_input 'git commit -am "x"' | expect deny git-workflow-guard.sh "commit -am"
bash_input 'git commit --no-verify -m "x"' | expect deny git-workflow-guard.sh "commit --no-verify"
bash_input 'git commit --amend --no-edit' | expect deny git-workflow-guard.sh "amend a pushed commit"
bash_input "git -C $work/main-wt commit -m x" | expect ask git-workflow-guard.sh "commit on main"
bash_input 'git commit -m "Add a thing (written by Claude Opus)"' | expect deny git-workflow-guard.sh "model name in the message"
bash_input "$(printf 'git commit -m "$(cat <<'"'"'EOF'"'"'\nSay "why", not git push --force origin main\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>\nEOF\n)"')" |
  expect allow git-workflow-guard.sh "heredoc message with quotes, a git command and the trailer"
bash_input 'git config user.name someone' | expect deny git-workflow-guard.sh "change git config"
bash_input 'git config --get user.name && git config user.email' | expect allow git-workflow-guard.sh "read git config"
bash_input 'git tag v2026.12.09.1' | expect deny git-workflow-guard.sh "create a tag"
bash_input 'git tag -l "v*"' | expect allow git-workflow-guard.sh "list tags"
bash_input 'echo "git push --force"' | expect allow git-workflow-guard.sh "a git command inside quotes"

echo "== github-guard"
bash_input 'gh release create v1' | expect deny github-guard.sh "release by hand"
bash_input 'gh api -X POST repos/o/r/releases -f tag_name=v1' | expect deny github-guard.sh "release through the API"
bash_input 'gh api repos/o/r/git/refs -f ref=refs/tags/v1 -f sha=abc' | expect deny github-guard.sh "tag through the API"
bash_input 'gh pr create --title "Add quiet hours" --body "b"' | expect ask github-guard.sh "open a pull request"
bash_input 'gh pr create --title "Add quiet hours with Claude Sonnet" --body "b"' | expect deny github-guard.sh "model name in a PR"
bash_input 'gh api repos/o/r/pulls -f title=t -f head=feat -f base=main' | expect ask github-guard.sh "open a pull request through the API"
bash_input 'gh pr merge 3 --squash' | expect ask github-guard.sh "merge"
bash_input 'gh api -X PUT repos/o/r/pulls/3/merge' | expect ask github-guard.sh "merge through the API"
bash_input 'gh api repos/o/r/pulls/3/ccr/auto_merge -X PUT -f merge_method=squash' | expect ask github-guard.sh "auto-merge"
bash_input 'gh workflow run deploy.yml -f tag=v1' | expect ask github-guard.sh "run a workflow"
bash_input 'gh api -X POST repos/o/r/actions/runs/5/rerun-failed-jobs' | expect ask github-guard.sh "re-run a job"
bash_input 'gh variable set DEPLOY_ENABLED --body true' | expect deny github-guard.sh "set a variable"
bash_input 'gh api -X PUT repos/o/r/environments/infra/secrets/X' | expect deny github-guard.sh "set a secret through the API"
bash_input 'gh pr review 3 --approve' | expect deny github-guard.sh "approve"
bash_input 'gh api repos/o/r/pulls/3 && gh run list --limit 5' | expect allow github-guard.sh "read"

echo "== azure-guard"
bash_input 'terraform -chdir=infra fmt -check -recursive && terraform -chdir=infra init -backend=false && terraform -chdir=infra validate' |
  expect allow azure-guard.sh "fmt, init -backend=false, validate"
bash_input 'terraform -chdir=infra plan' | expect deny azure-guard.sh "plan"
bash_input 'terraform apply -auto-approve' | expect deny azure-guard.sh "apply"
bash_input 'terraform -chdir=infra init' | expect deny azure-guard.sh "init with the backend"
bash_input 'az keyvault secret show --vault-name kv --name TelegramBotToken' | expect deny azure-guard.sh "read a secret"
bash_input 'az storage account keys list -n st' | expect deny azure-guard.sh "list storage keys"
bash_input 'az functionapp restart -g rg -n func' | expect ask azure-guard.sh "restart the app"
bash_input 'az functionapp config appsettings list -g rg -n func --query "[].name"' | expect allow azure-guard.sh "list setting names"
bash_input 'echo terraform apply' | expect allow azure-guard.sh "a word in an argument"

echo "== forbidden-files-guard"
bash_input 'git commit -m x' | expect allow forbidden-files-guard.sh "nothing forbidden staged"
echo '{}' > local.settings.json && g add -f local.settings.json
bash_input 'git commit -m x' | expect deny forbidden-files-guard.sh "local.settings.json staged"
git restore -q --staged local.settings.json && rm local.settings.json

echo "== changelog-guard"
echo "// change" >> src/A.cs && g add src/A.cs
bash_input 'git commit -m "Change A"' | expect deny changelog-guard.sh "code without a section"
bash_input "$(printf 'git commit -m "$(cat <<'"'"'EOF'"'"'\nTidy A\n\nNo-changelog: internal only\nEOF\n)"')" | expect allow changelog-guard.sh "code with a No-changelog trailer"
cp CHANGELOG.md CHANGELOG.main
{ sed -n '1,2p' CHANGELOG.main; cat <<'EOF'
## [falcon] - 2026-12-09

### Setup required
- **`AlertQuietHours`**: optional (default empty)
  - Where: App Setting (`app_settings`)
  - Value: `HH:mm-HH:mm`
  - Apply: `infra` workflow

### Contract changes
- **App Setting `AlertQuietHours`** (compatible)
  - Before: none
  - After: `HH:mm-HH:mm`
  - Affects: nothing
  - Migration: none

### Fixed
- Fixed a repeated alert. (#14)

EOF
sed -n '3,$p' CHANGELOG.main; } > CHANGELOG.md
g add CHANGELOG.md
bash_input 'git commit -m "Add quiet hours"' | expect allow changelog-guard.sh "code with a valid new section"
sed -i.bak -e 's/ (compatible)/ (breaking)/' -e '/  - Where:/d' CHANGELOG.md && g add CHANGELOG.md
bash_input 'git commit -m "Add quiet hours"' | expect deny changelog-guard.sh "breaking without migration, no Where"
sed -i.bak -e 's/^## \[falcon\]/## [v2026.12.09.7-falcon]/' -e 's/ (breaking)/ (compatible)/' CHANGELOG.md && g add CHANGELOG.md
bash_input 'git commit -m "Add quiet hours"' | expect deny changelog-guard.sh "a version written by hand"
cp CHANGELOG.main CHANGELOG.md && sed -i.bak 's/^- Fixed something/- Refactored something in a1b2c3d/' CHANGELOG.md && g add CHANGELOG.md
bash_input 'git commit -m "x" -m "No-changelog: internal"' | expect allow changelog-guard.sh "old sections keep only the structural rules"
cp CHANGELOG.main CHANGELOG.md && rm -f CHANGELOG.md.bak && g add CHANGELOG.md && git restore -q --staged src/A.cs && git checkout -q src/A.cs
echo "more" >> docs/adr/0002-draft.md && g add docs/adr/0002-draft.md
bash_input 'git commit -m "Docs"' | expect allow changelog-guard.sh "docs only"
git restore -q --staged docs/adr/0002-draft.md && git checkout -q docs/adr/0002-draft.md

echo "== format-guard"
mkdir -p "$work/bin"
cat > "$work/bin/dotnet" <<'EOF'
#!/bin/sh
# A stand-in for `dotnet format whitespace --verify-no-changes`: a file that holds BAD is not formatted.
for arg; do case "$arg" in *.cs) grep -q BAD "$arg" && exit 2 ;; esac; done
exit 0
EOF
chmod +x "$work/bin/dotnet"
echo "// ok" >> src/A.cs && g add src/A.cs
bash_input 'git commit -m x' | PATH="$work/bin:$PATH" expect allow format-guard.sh "formatted C#"
echo "// BAD" >> src/A.cs && g add src/A.cs
bash_input 'git commit -m x' | PATH="$work/bin:$PATH" expect deny format-guard.sh "unformatted C#"
git restore -q --staged src/A.cs && git checkout -q src/A.cs

echo "== adr-guard"
adr="$work/repo/docs/adr/0001-pick-a-store.md"
tool_input Edit "{\"file_path\": \"$adr\", \"old_string\": \"We use blobs.\", \"new_string\": \"We use tables.\"}" | expect deny adr-guard.sh "edit the Decision"
tool_input Edit "{\"file_path\": \"$adr\", \"old_string\": \"- Status: Accepted\", \"new_string\": \"- Status: Superseded by ADR-0003\"}" | expect allow adr-guard.sh "change the status line"
tool_input Edit "{\"file_path\": \"$adr\", \"old_string\": \"## Updates\", \"new_string\": \"## Updates\\n\\n- 2026-12-09: note\"}" | expect allow adr-guard.sh "add an update"
tool_input Write "{\"file_path\": \"$adr\", \"content\": \"$(sed 's/blobs/tables/' "$adr" | awk '{printf "%s\\n", $0}')\"}" | expect deny adr-guard.sh "rewrite with another Decision"
tool_input Write "{\"file_path\": \"$adr\", \"content\": \"$(sed 's/Cheap./Cheap and simple./' "$adr" | awk '{printf "%s\\n", $0}')\"}" | expect allow adr-guard.sh "rewrite another section"
tool_input Edit "{\"file_path\": \"$work/repo/docs/adr/0002-draft.md\", \"old_string\": \"We use blobs.\", \"new_string\": \"We use tables.\"}" | expect allow adr-guard.sh "edit a proposed ADR"

# Back to the pushed state of `feat`, with nothing staged.
reset_repo() {
  cd "$work/repo" && git checkout -q feat && git reset -q --hard origin/feat && git clean -fdq
}

# A PATH without dotnet, for the cases that check what happens on a machine that has none.
mkdir -p "$work/nodotnet"
for tool in git python3 awk sed grep tr mktemp cat cp rm mkdir dirname basename sort head tail wc env bash sh date cut; do
  ln -sf "$(command -v "$tool")" "$work/nodotnet/$tool"
done

post_input() { python3 -c 'import json, sys; print(json.dumps({"tool_name": "Bash", "cwd": sys.argv[1], "tool_input": {"command": sys.argv[2]}, "tool_response": {"stdout": sys.argv[3]}}))' "$work/repo" "$1" "$2"; }
stop_input() { python3 -c 'import json, sys; print(json.dumps({"hook_event_name": "Stop", "cwd": sys.argv[1], "stop_hook_active": sys.argv[2] == "1"}))' "$work/repo" "$1"; }

echo "== test-guard"
reset_repo
echo "// change" >> src/A.cs && g add src/A.cs
bash_input 'git commit -m "Change A"' | expect deny test-guard.sh "code without a test"
bash_input 'git commit -m "Reword a comment" -m "No-test: comment only"' | expect allow test-guard.sh "code with a No-test trailer"
mkdir -p tests && echo "class ATests {}" > tests/ATests.cs && g add tests/ATests.cs
bash_input 'git commit -m "Change A"' | expect allow test-guard.sh "code with a test"
reset_repo
echo "more" >> docs/adr/0002-draft.md && g add docs/adr/0002-draft.md
bash_input 'git commit -m "Docs"' | expect allow test-guard.sh "docs only"

echo "== verification (dotnet stand-in on the PATH)"
reset_repo
export PATH="$work/bin:$PATH"
echo "// change" >> src/A.cs && g add src/A.cs
bash_input 'git commit -m "Change A"' | expect deny verification-guard.sh "commit code that was not tested"
post_input 'dotnet test -c Release 2>&1 | tail -5' 'Failed!  - Failed: 1, Passed: 9' | expect allow verification-recorder.sh "a failing run"
bash_input 'git commit -m "Change A"' | expect deny verification-guard.sh "a failing run records nothing"
post_input 'dotnet build -c Release && dotnet test -c Release' 'Passed!  - Failed: 0, Passed: 10' | expect allow verification-recorder.sh "a passing run"
bash_input 'git commit -m "Change A"' | expect allow verification-guard.sh "commit the tested code"
echo "// later" >> src/A.cs
bash_input 'git commit -m "Change A"' | expect deny verification-guard.sh "the code changed after the run"
stop_input 0 | expect deny verification-stop.sh "stop with untested code"
stop_input 1 | expect allow verification-stop.sh "stop asks only once"
post_input 'dotnet test' 'Passed!' | expect allow verification-recorder.sh "run again"
stop_input 0 | expect allow verification-stop.sh "stop with tested code"
g commit -q -am "Change A" -m "No-test: fixture"
bash_input 'git push' | expect deny verification-guard.sh "push without the pre-PR check"
post_input 'bash .claude/skills/check-before-pr/scripts/check.sh' "$(printf '== result\nPASSED')" | expect allow verification-recorder.sh "check.sh passed"
bash_input 'git push' | expect allow verification-guard.sh "push what was checked"
echo "// after the check" >> src/A.cs && g commit -q -am "More" -m "No-test: fixture"
bash_input 'git push' | expect deny verification-guard.sh "push a commit made after the check"
reset_repo && git checkout -q --detach origin/main
stop_input 0 | expect allow verification-stop.sh "stop with no code change"
reset_repo
PATH="$work/nodotnet" bash_input 'git push' | PATH="$work/nodotnet" expect allow verification-guard.sh "no dotnet: allowed with a note"

echo "== docs-sync-guard"
reset_repo
mkdir -p src/PostAgent.Core/Shared/Settings
printf 'public sealed class AgentOptions\n{\n}\n' > src/PostAgent.Core/Shared/Settings/AgentOptions.cs
g add src/PostAgent.Core && g commit -q -m "Options" && git push -q origin feat 2>/dev/null
sed -i.bak 's/^{$/{\n    public int QuietHours { get; set; } = 0;/' src/PostAgent.Core/Shared/Settings/AgentOptions.cs && rm -f src/PostAgent.Core/Shared/Settings/AgentOptions.cs.bak
g add src/PostAgent.Core/Shared/Settings/AgentOptions.cs
bash_input 'git commit -m "Add quiet hours"' | expect deny docs-sync-guard.sh "a setting without its docs"
bash_input 'git commit -m "Add quiet hours" -m "No-docs: renamed in a later commit"' | expect allow docs-sync-guard.sh "a setting with a No-docs trailer"
mkdir -p docs/user-guide src/PostAgent.Functions
echo "QuietHours" > docs/user-guide/configuration.md && echo "{}" > src/PostAgent.Functions/local.settings.json.example
g add docs/user-guide/configuration.md src/PostAgent.Functions/local.settings.json.example
bash_input 'git commit -m "Add quiet hours"' | expect allow docs-sync-guard.sh "a setting with its docs"
reset_repo
echo "# New" > docs/adr/0003-new.md && g add docs/adr/0003-new.md
bash_input 'git commit -m "Record a decision"' | expect deny docs-sync-guard.sh "an ADR without its index row"
reset_repo
mkdir -p src/PostAgent.Core/QuietHours && echo "class Q {}" > src/PostAgent.Core/QuietHours/Q.cs && g add src/PostAgent.Core/QuietHours/Q.cs
bash_input 'git commit -m "Add quiet hours"' | expect deny docs-sync-guard.sh "a new feature folder without the folder tree"
reset_repo
mkdir -p src/PostAgent.Functions && printf '[Function("Stats")]\n' > src/PostAgent.Functions/StatsFunction.cs && g add src/PostAgent.Functions/StatsFunction.cs
bash_input 'git commit -m "Add the stats function" -m "No-test: fixture"' | expect deny docs-sync-guard.sh "a new function without the container test"
mkdir -p tests/PostAgent.UnitTests && echo "// StatsFunction" > tests/PostAgent.UnitTests/ServiceCollectionExtensionsTests.cs && g add tests/PostAgent.UnitTests/ServiceCollectionExtensionsTests.cs
bash_input 'git commit -m "Add the stats function"' | expect allow docs-sync-guard.sh "a new function with the container test"

echo "== personal-data-guard"
reset_repo
# Built at run time, so this file holds no value the guard would block.
real_phone="+380 50 $((300 + 81)) $((10 + 4)) $((50 + 9))"
real_mail="ivan.petrenko$(printf '@')gmail.com"
real_chat="-100$((1800000000 + 2468135))"
printf 'Phone: %s\n' "$real_phone" > notes.md && g add notes.md
bash_input 'git commit -m x' | expect deny personal-data-guard.sh "a phone number"
printf 'Write to %s\n' "$real_mail" > notes.md && g add notes.md
bash_input 'git commit -m x' | expect deny personal-data-guard.sh "an email"
printf 'TelegramChatId = "%s"\n' "$real_chat" > notes.md && g add notes.md
bash_input 'git commit -m x' | expect deny personal-data-guard.sh "a chat id"
printf 'chat_id: %s\n' "$((500000000 + 2468135))" > notes.md && g add notes.md
bash_input 'git commit -m x' | expect deny personal-data-guard.sh "a user chat id"
printf 'Phone +380671234567, someone@example.com, chat -1001234567890, chat_id 123456789, at 20261125070000\n' > notes.md && g add notes.md
bash_input 'git commit -m x' | expect allow personal-data-guard.sh "placeholders"

echo "== deploy-order-guard"
reset_repo && git checkout -q -B split origin/main
mkdir -p infra && echo 'variable "quiet_hours" {}' > infra/variables.tf
cp CHANGELOG.md CHANGELOG.main
{ sed -n '1,2p' CHANGELOG.main; printf '%s\n' '## [falcon] - 2026-12-09' '' '### Setup required' '- **`QuietHours`**: required, the app does not start without it' '  - Where: App Setting (`app_settings`)' '  - Value: `23:00-07:00`' '  - Apply: `infra` workflow before the code' ''; sed -n '3,$p' CHANGELOG.main; } > CHANGELOG.md
rm CHANGELOG.main
g add infra/variables.tf CHANGELOG.md && g commit -q -m "Add the quiet hours setting"
bash_input 'gh pr create --title "Add quiet hours" --body b' | expect allow deploy-order-guard.sh "infra and its setting alone"
echo "// uses QuietHours" >> src/A.cs && g commit -q -am "Use quiet hours"
bash_input 'gh pr create --title "Add quiet hours" --body b' | expect deny deploy-order-guard.sh "a required setting with the code that needs it"
bash_input 'gh api repos/o/r/pulls -f title=t -f head=feat -f base=main' | expect deny deploy-order-guard.sh "the same through the API"
bash_input 'gh pr view 3' | expect allow deploy-order-guard.sh "reading a pull request"

# Ukrainian text is built at run time, so this file stays English for language-guard.
uk="$(printf '\320\232\320\276\320\274\320\265\320\275\321\202\320\260\321\200')"

echo "== commit-message-guard"
reset_repo
bash_input 'git commit -m "Add alert quiet hours"' | expect allow commit-message-guard.sh "an imperative subject"
bash_input "$(printf 'git commit -m "$(cat <<'"'"'EOF'"'"'\nAdd alert quiet hours\n\nAlerts at night woke the owner; the text «%s» stays.\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>\nEOF\n)"' "$uk")" |
  expect allow commit-message-guard.sh "heredoc with a body, a quoted Ukrainian text and the trailer"
bash_input 'grep -m 1 x CHANGELOG.md && git commit -m "Add alert quiet hours"' | expect allow commit-message-guard.sh "an option of another command"
bash_input 'git commit --amend --no-edit' | expect allow commit-message-guard.sh "no message to read"
bash_input 'git commit -m "Added alert quiet hours"' | expect deny commit-message-guard.sh "past tense"
bash_input 'git commit -m "Add alert quiet hours."' | expect deny commit-message-guard.sh "a trailing period"
bash_input 'git commit -m "fix: quiet hours"' | expect deny commit-message-guard.sh "a conventional-commit type"
bash_input 'git commit -m "WIP"' | expect deny commit-message-guard.sh "a placeholder"
bash_input 'git commit -m "Add quiet hours to the alerts so that the owner is not woken up at night by them"' | expect deny commit-message-guard.sh "a subject over 72 characters"
bash_input "git commit -m \"Add $uk\"" | expect deny commit-message-guard.sh "a Ukrainian subject"
bash_input "$(printf 'git commit -m "$(cat <<'"'"'EOF'"'"'\nAdd alert quiet hours\nWhy: night alerts\nEOF\n)"')" | expect deny commit-message-guard.sh "no blank line before the body"
bash_input 'git commit -m "Add alert quiet hours" -m "Night alerts woke the owner."' | expect allow commit-message-guard.sh "a body in a second -m"

echo "== instructions-size-guard"
reset_repo
mkdir -p .apm/instructions
awk 'BEGIN { for (i = 1; i <= 80; i++) print "- rule " i }' > .apm/instructions/src.instructions.md && g add .apm/instructions/src.instructions.md
bash_input 'git commit -m "Add rules"' | expect deny instructions-size-guard.sh "an instruction of 80 lines"
awk 'BEGIN { for (i = 1; i <= 40; i++) print "- rule " i }' > .apm/instructions/src.instructions.md && g add .apm/instructions/src.instructions.md
bash_input 'git commit -m "Add rules"' | expect allow instructions-size-guard.sh "an instruction of 40 lines"
awk 'BEGIN { for (i = 1; i <= 80; i++) print "- line " i }' > src/AGENTS.md && g add src/AGENTS.md
bash_input 'git commit -m "Add notes"' | expect allow instructions-size-guard.sh "a generated AGENTS.md is not an instruction"

echo "== package-version-guard"
reset_repo
printf '<Project>\n  <ItemGroup>\n    <PackageReference Include="Polly" Version="8.5.0" />\n  </ItemGroup>\n</Project>\n' > src/A.csproj && g add src/A.csproj
bash_input 'git commit -m "Add Polly"' | expect deny package-version-guard.sh "a version in a project file"
sed -i.bak 's/ Version="8.5.0"//' src/A.csproj && rm src/A.csproj.bak && g add src/A.csproj
printf '<Project>\n  <ItemGroup>\n    <PackageVersion Include="Polly" Version="8.5.0" />\n  </ItemGroup>\n</Project>\n' > Directory.Packages.props && g add Directory.Packages.props
bash_input 'git commit -m "Add Polly"' | expect allow package-version-guard.sh "the version in Directory.Packages.props"
mkdir -p tools && printf '#:package Azure.Identity@1.13.0\n' > tools/run.cs && g add tools/run.cs
bash_input 'git commit -m "Add a tool"' | expect deny package-version-guard.sh "a version in #:package"
git restore -q --staged tools/run.cs && printf 'echo "<PackageReference Include=\\"X\\" Version=\\"1\\" />"\n' > notes.sh && g add notes.sh
bash_input 'git commit -m "Add notes"' | expect allow package-version-guard.sh "a project line quoted in a script"

echo "== language-guard"
reset_repo
mkdir -p docs && printf 'The bot answers «%s» and shows **%s**.\n' "$uk" "$uk" > docs/guide.md
printf 'var text = "%s"; // the reader sees this\n' "$uk" >> src/A.cs
g add docs/guide.md src/A.cs
bash_input 'git commit -m "Add a guide"' | expect allow language-guard.sh "Ukrainian in quotes and in a string literal"
printf '// %s\n' "$uk" >> src/A.cs && g add src/A.cs
bash_input 'git commit -m "Add a guide"' | expect deny language-guard.sh "a Ukrainian C# comment"
reset_repo
printf 'Then the %s goes out.\n' "$uk" > docs/guide.md && g add docs/guide.md
bash_input 'git commit -m "Add a guide"' | expect deny language-guard.sh "Ukrainian prose in docs"

echo "== pr-description-guard"
reset_repo
bash_input 'gh pr create --title "Change A" --body "Changes A."' | expect deny pr-description-guard.sh "code without a section and no word on it"
bash_input 'gh pr create --title "Change A" --body "No changelog: internal only."' | expect allow pr-description-guard.sh "code without a section, said so"
bash_input 'gh pr create --title "Changed A (#12)" --body "No changelog: internal only."' | expect deny pr-description-guard.sh "a past-tense title with a number"
bash_input 'gh api repos/o/r/pulls -f "title=[WIP] Change A" -f head=feat -f base=main' | expect deny pr-description-guard.sh "a tag in the title through the API"
git checkout -q split
bash_input 'gh pr create --title "Add quiet hours" --body "Adds quiet hours."' | expect deny pr-description-guard.sh "a Setup required step left out"
bash_input "$(printf 'gh pr create --title "Add quiet hours" --body-file - <<'"'"'EOF'"'"'\nAdds quiet hours.\n\nBefore merging: set `QuietHours` and run the infra workflow.\nEOF')" |
  expect allow pr-description-guard.sh "the step named in a heredoc body"
bash_input 'gh pr view 3' | expect allow pr-description-guard.sh "reading a pull request"

echo "== orient-guard (the project from CLAUDE_PROJECT_DIR, as Claude Code sets it)"
export CLAUDE_PROJECT_DIR="$project"
transcript="$work/transcript.jsonl"
edit_input() { python3 -c 'import json, sys; print(json.dumps({"tool_name": "Edit", "transcript_path": sys.argv[1], "tool_input": {"file_path": sys.argv[2], "old_string": "a", "new_string": "b"}}))' "$transcript" "$1"; }
echo '{"type":"user","message":"Contents of '"$project"'/CLAUDE.md"}' > "$transcript"
edit_input "$project/infra/main.tf" | expect deny orient-guard.sh "a file whose folder rules were not read"
edit_input "$project/src/PostAgent.Core/Quiet/QuietHours.cs" | expect deny orient-guard.sh "a new file under a folder with rules"
edit_input "$project/README.md" | expect allow orient-guard.sh "a file in the root"
edit_input "$work/elsewhere/notes.md" | expect allow orient-guard.sh "a file outside the project"
echo '{"type":"attachment","content":"Contents of '"$project"'/infra/CLAUDE.md"}' >> "$transcript"
edit_input "$project/infra/main.tf" | expect allow orient-guard.sh "the folder rules were read"
edit_input "$project/prompts/chat.md" | expect deny orient-guard.sh "another folder whose rules were not read"
echo '{"type":"user","content":"Blocked: prompts/AGENTS.md has not been read. Read prompts/AGENTS.md with the Read tool first"}' >> "$transcript"
edit_input "$project/prompts/chat.md" | expect deny orient-guard.sh "the guard's own message is not a read"
echo '{"type":"attachment","content":"Contents of '"$project"'/prompts/AGENTS.md"}' >> "$transcript"
edit_input "$project/prompts/chat.md" | expect allow orient-guard.sh "the folder AGENTS.md was read"
echo '{"type":"attachment","content":"Contents of '"$project"'/src/PostAgent.Core/AGENTS.md"}' >> "$transcript"
edit_input "$project/src/PostAgent.Core/Quiet/QuietHours.cs" | expect deny orient-guard.sh "C# before the code conventions were read"
edit_input "$project/src/PostAgent.Core/PostAgent.Core.csproj" | expect allow orient-guard.sh "a project file needs only the folder rules"
echo '{"type":"assistant","content":"I will read docs/developer-guide/code-conventions.md and '"$project"'/docs/developer-guide/code-conventions.md"}' >> "$transcript"
edit_input "$project/src/PostAgent.Core/Quiet/QuietHours.cs" | expect deny orient-guard.sh "a mention of the conventions is not a read"
echo '{"type":"assistant","message":{"content":[{"type":"tool_use","name":"Read","input":{"file_path":"'"$project"'/docs/developer-guide/code-conventions.md"}}]}}' >> "$transcript"
edit_input "$project/src/PostAgent.Core/Quiet/QuietHours.cs" | expect allow orient-guard.sh "C# after the folder rules and the conventions were read"
edit_input "$project/src/PostAgent.Core/Quiet/QuietWindow.cs" | expect allow orient-guard.sh "one read of the conventions serves the whole session"

echo "== generated-files-guard"
edit_input "$project/.claude/skills/sdlc/SKILL.md" | expect deny generated-files-guard.sh "a deployed skill"
edit_input "$project/.claude/hooks/signal-feed/lib/hook.sh" | expect deny generated-files-guard.sh "a deployed hook"
edit_input "$project/infra/AGENTS.md" | expect deny generated-files-guard.sh "a compiled AGENTS.md"
edit_input "$project/CLAUDE.md" | expect deny generated-files-guard.sh "a generated CLAUDE.md"
edit_input "$project/apm.lock.yaml" | expect deny generated-files-guard.sh "the lockfile"
edit_input "$project/.apm/skills/sdlc/SKILL.md" | expect allow generated-files-guard.sh "a skill source"
edit_input "$project/.claude/settings.local.json" | expect allow generated-files-guard.sh "local settings"
edit_input "$project/CLAUDE.local.md" | expect allow generated-files-guard.sh "a personal CLAUDE.local.md"
edit_input "$work/elsewhere/AGENTS.md" | expect allow generated-files-guard.sh "a file outside the project"
unset CLAUDE_PROJECT_DIR

echo "== apm-sync-guard (an apm stand-in on the PATH: its audit fails while .apm/drift exists)"
reset_repo
mkdir -p .githooks && cp "$project/.githooks/lib.sh" .githooks/ && g add .githooks && g commit -qm "Add the git hooks library"
printf '#!/bin/sh\n[ "$1" = audit ] && [ -e .apm/drift ] && exit 1\nexit 0\n' > "$work/bin/apm"
chmod +x "$work/bin/apm"
echo "// change" >> src/A.cs && g add src/A.cs
bash_input 'git commit -m "Change A"' | expect allow apm-sync-guard.sh "a commit outside the agent configuration"
git restore -q --staged src/A.cs && git checkout -q src/A.cs
mkdir -p .apm/skills/x && echo "# x" > .apm/skills/x/SKILL.md && g add .apm/skills/x/SKILL.md
bash_input 'git commit -m "Add a skill"' | expect allow apm-sync-guard.sh "sources and generated files in step"
echo "drift" > .apm/drift
bash_input 'git commit -m "Add a skill"' | expect deny apm-sync-guard.sh "generated files that do not match the sources"
rm .apm/drift && mkdir -p .claude/skills/x && echo "# x" > .claude/skills/x/SKILL.md && g add .claude/skills/x/SKILL.md && echo "more" >> .claude/skills/x/SKILL.md
bash_input 'git commit -m "Add a skill"' | expect deny apm-sync-guard.sh "a regenerated file left unstaged"
g add .claude/skills/x/SKILL.md
echo "# rules" > docs/AGENTS.md
bash_input 'git commit -m "Add a skill"' | expect deny apm-sync-guard.sh "a new generated file left untracked"
rm docs/AGENTS.md
bash_input 'git commit -m "Add a skill"' | PATH="$work/nodotnet" expect deny apm-sync-guard.sh "no APM to check with"
g config core.hooksPath .githooks
bash_input 'git commit -m "Add a skill"' | PATH="$work/nodotnet" expect allow apm-sync-guard.sh "the pre-commit hook regenerates"
g config --unset core.hooksPath

echo
count="$(wc -l < "$failures" | tr -d ' ')"
if [ "$count" -eq 0 ]; then echo "PASSED"; else echo "FAILED: $count"; fi
[ "$count" -eq 0 ]
