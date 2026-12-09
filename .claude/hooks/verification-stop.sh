#!/usr/bin/env bash
# Stop: Claude does not finish while the code it changed has not passed the tests (root CLAUDE.md: build and tests pass
# before you finish a task). Asks once per stop; without `dotnet` on the machine it stays silent.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

[ "$(hook_field stop_hook_active)" = True ] && exit 0
command -v dotnet >/dev/null 2>&1 || exit 0
cd "$(hook_field cwd)" 2>/dev/null || true
cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0
. "$HOOKS_DIR/lib/verification.sh"

code="$(code_of "$(worktree_tree)")"
main="$(code_of 'origin/main^{tree}' 2>/dev/null)"
[ "$code" = "$main" ] && exit 0                    # nothing changed in the code
[ "$code" = "$(recorded tests-passed)" ] && exit 0  # changed and tested

deny "The code changed since the last passing test run. Run \`dotnet build -c Release && dotnet test -c Release\` before you finish," \
  "or say in your summary why they could not run (sdlc, Verify)."
