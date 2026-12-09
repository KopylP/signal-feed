#!/usr/bin/env bash
# PreToolUse (Bash): the Verify and Gate phases of the `sdlc` skill, before the code leaves the working tree.
#   git commit of code: `dotnet test` must have passed on exactly this code (root CLAUDE.md: build and tests pass before you finish)
#   git push of a branch that changes code or infra: check-before-pr's check.sh must have PASSED on exactly the pushed tree
# Without `dotnet` on the machine nothing can be verified: the call goes on and Claude is told to report it.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
case "$command" in *git*) ;; *) exit 0 ;; esac
invocation="$(git_invocations "$command" | awk '$2 == "commit" || $2 == "push" { print; exit }')"
[ -n "$invocation" ] || exit 0
set -f; set -- $invocation; set +f
dir="$1"; action="$2"
cd "$dir" 2>/dev/null && cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0
. "$HOOKS_DIR/lib/verification.sh"

code_pattern='^(src|tests|prompts)/|^(Directory\.Build\.props|Directory\.Packages\.props|SignalFeed\.slnx|\.editorconfig)$'

if [ "$action" = commit ]; then
  staged_files | grep -qE "$code_pattern" || exit 0
  command -v dotnet >/dev/null 2>&1 ||
    note "dotnet is not installed here, so the build and the tests of this commit could not run. Say so in your report (sdlc, Verify)."
  [ "$(recorded tests-passed)" = "$(code_of "$(worktree_tree)")" ] && exit 0
  deny "Blocked: the code changed since the last passing test run (sdlc, Verify)." \
    "Run \`dotnet build -c Release && dotnet test -c Release\` (or check-before-pr's check.sh) on this code, then commit."
fi

# push
git diff --name-only origin/main...HEAD 2>/dev/null | grep -qE "$code_pattern|^infra/" || exit 0
command -v dotnet >/dev/null 2>&1 ||
  note "dotnet is not installed here, so check-before-pr's check.sh could not pass before this push. Say so in your report (sdlc, Gate)."
[ "$(recorded check-passed)" = "$(git rev-parse 'HEAD^{tree}')" ] && exit 0
deny "Blocked: check-before-pr has not passed on what you push (sdlc: phase 10, Gate, comes before the push)." \
  "Run \`bash .claude/skills/check-before-pr/scripts/check.sh\` with everything committed, answer its judgment questions, then push."
