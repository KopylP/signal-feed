#!/usr/bin/env bash
# PreToolUse (Bash): what we write about the project is English (root CLAUDE.md, Language). Added lines with Cyrillic are
# blocked unless it is text a Telegram reader sees: quoted («...», "...", `...`, a **label** in Markdown) or a C# string literal.
# CHANGELOG.md and images are not checked. Calibrated on the whole repository: no line of it is blocked but one old comment.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
cd "$dir" && cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0

found="$(git diff --cached -U0 --diff-filter=ACMR | LC_ALL=C awk -f "$HOOKS_DIR/lib/english-only.awk" | head -10)"
[ -n "$found" ] || exit 0
deny "Blocked: added lines are not English (root CLAUDE.md, Language: English for code, comments, docs, Terraform, workflows; Ukrainian only where the Telegram reader sees it):" \
  "$found" \
  "Write it in English. Quote text the reader sees in «» (or keep it in a C# string literal); a C# comment is always English."
