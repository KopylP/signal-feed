#!/usr/bin/env bash
# PreToolUse (Bash): a staged instruction stays short (root AGENTS.md, Keep the docs current: "keep every instruction short
# (about 60 lines at most)"). The limit is 70 lines, so "about" and the frontmatter have room; what does not fit belongs in docs/ or a skill.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

limit=70
command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
cd "$dir" && cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0

long="$(staged_files ACMR | grep -E '^\.apm/instructions/.*\.instructions\.md$' | while IFS= read -r file; do
  lines="$(git show ":$file" | wc -l | tr -d ' ')"
  [ "$lines" -le "$limit" ] || echo "- $file: $lines lines"
done)"
[ -n "$long" ] || exit 0
deny "Blocked: an instruction is longer than $limit lines (root AGENTS.md: keep every instruction short, about 60 lines at most):" "$long" \
  "Move the detail to the matching guide in docs/ or to a skill, and keep one line that points to it."
