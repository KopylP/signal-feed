#!/usr/bin/env bash
# PreToolUse (Bash): a commit that changes the agent's code changes its tests too (sdlc, Build test first:
# "a bug fix comes with a test that fails without the fix"; tests/PostAgent.UnitTests/AGENTS.md).
# A change no test can see (a comment, a log line, a rename the compiler checks) says why with a `No-test: <reason>` trailer.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
cd "$dir" && cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0

staged="$(staged_files ACMRD)"
printf '%s\n' "$staged" | grep -qE '^src/.*\.cs$' || exit 0
printf '%s\n' "$staged" | grep -qE '^tests/' && exit 0
has_trailer No-test "$command" && exit 0

deny "Blocked: this commit changes code in src/ but no test in tests/ (sdlc: write the failing test, then the code)." \
  "Add or change the test that shows the new behavior or fails without the fix, and stage it." \
  "If no test can see the change, add the trailer \`No-test: <reason>\` to the commit message."
