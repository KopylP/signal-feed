#!/usr/bin/env bash
# Tests for the guard hooks and the changelog rules. Run from anywhere: bash .claude/hooks/tests/guards.test.sh
# Each case feeds a hook the JSON Claude Code sends and checks the decision: deny (exit 2), ask (JSON) or allow (exit 0).
set -u

hooks="$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)"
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
cp -R "$project/.claude/skills/write-changelog/scripts" .claude/skills/write-changelog/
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

echo
count="$(wc -l < "$failures" | tr -d ' ')"
if [ "$count" -eq 0 ]; then echo "PASSED"; else echo "FAILED: $count"; fi
[ "$count" -eq 0 ]
