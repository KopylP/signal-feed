#!/usr/bin/env bash
# PostToolUse (Bash): remembers which code passed the tests and the pre-PR check, for verification-guard.sh and verification-stop.sh.
#   `dotnet test` that passed       -> tests-passed: the code paths of the working tree
#   check-before-pr's check.sh PASSED -> check-passed: the whole working tree (and tests-passed)
# PostToolUse runs only for commands that exit 0; the output is read too, because `| tail` hides a failing exit code.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
case "$command" in *dotnet*|*check.sh*) ;; *) exit 0 ;; esac
cd "$(hook_field cwd)" 2>/dev/null || true
git rev-parse --show-toplevel >/dev/null 2>&1 || exit 0
cd "$(git rev-parse --show-toplevel)" || exit 0
. "$HOOKS_DIR/lib/verification.sh"

output="$(hook_field tool_response.stdout)"
words="$(simple_commands "$command")"

if printf '%s\n' "$words" | grep -q 'check-before-pr/scripts/check\.sh'; then
  [ "$(printf '%s\n' "$output" | grep -v '^[[:space:]]*$' | tail -n 1)" = PASSED ] || exit 0
  tree="$(worktree_tree)"
  record check-passed "$tree"
  record tests-passed "$(code_of "$tree")"
elif printf '%s\n' "$words" | grep -qE '^dotnet test( |$)'; then
  printf '%s\n' "$output" | grep -qE 'Failed!|Build FAILED|error [A-Z]+[0-9]+' && exit 0
  record tests-passed "$(code_of "$(worktree_tree)")"
fi
exit 0
