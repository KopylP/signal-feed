#!/usr/bin/env bash
# PreToolUse (Bash): blocks `git commit` while files that must never be committed are staged (root CLAUDE.md, "Never commit").
# .gitignore already keeps them out; this catches `git add -f`.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0

forbidden='(^|/)(local\.settings\.json|terraform\.tfvars|backend\.tf|crash\.log)$|\.tfstate(\.|$)|(^|/)\.terraform/|\.session$|(^|/)\.env($|\.)'
staged="$(git -C "$dir" diff --cached --name-only 2>/dev/null | grep -E "$forbidden" | grep -v '\.example$' || true)"

[ -z "$staged" ] || deny "Blocked: these files must never be committed (secrets, state, local settings):" "$staged" \
  "Unstage them with: git restore --staged <file>"
exit 0
