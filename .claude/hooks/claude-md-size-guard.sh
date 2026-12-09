#!/usr/bin/env bash
# PreToolUse (Bash): a staged CLAUDE.md stays short (root CLAUDE.md, Keep the docs current: "keep every CLAUDE.md short
# (about 60 lines at most)"). The limit is 70 lines, so "about" has room; what does not fit belongs in docs/ or a skill.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

limit=70
command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
cd "$dir" && cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0

long="$(staged_files ACMR | grep -E '(^|/)CLAUDE\.md$' | while IFS= read -r file; do
  lines="$(git show ":$file" | wc -l | tr -d ' ')"
  [ "$lines" -le "$limit" ] || echo "- $file: $lines lines"
done)"
[ -n "$long" ] || exit 0
deny "Blocked: a CLAUDE.md is longer than $limit lines (root CLAUDE.md: keep every CLAUDE.md short, about 60 lines at most):" "$long" \
  "Move the detail to the matching guide in docs/ or to a skill, and keep one line that points to it."
