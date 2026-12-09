#!/usr/bin/env bash
# PreToolUse (Edit, Write): before changing a file, Claude has read the rules of its folder (root AGENTS.md: "Rules for each
# part live in the AGENTS.md of its folder"; sdlc, Orient). The nearest AGENTS.md (or CLAUDE.md, which imports it) above the file,
# below the root, must appear in the session transcript (Claude Code loads it when a file of that folder is read).
# Files outside the project are not checked. APM deploys this script under .claude/hooks/, so the root comes from Claude Code.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

file="$(hook_field tool_input.file_path)"
transcript="$(hook_field transcript_path)"
[ -n "$file" ] && [ -r "$transcript" ] || exit 0
root="${CLAUDE_PROJECT_DIR:-$(git rev-parse --show-toplevel 2>/dev/null)}"
[ -n "$root" ] || exit 0
root="$(CDPATH='' cd -- "$root" && pwd)"
case "$file" in "$root"/*) ;; *) exit 0 ;; esac

dir="$(dirname -- "$file")"
guide=""
while [ "$dir" != "$root" ] && [ "${#dir}" -gt "${#root}" ]; do
  for name in AGENTS.md CLAUDE.md; do
    [ -f "$dir/$name" ] && { guide="$dir"; break 2; }
  done
  dir="$(dirname -- "$dir")"
done
[ -n "$guide" ] || exit 0
relative="${guide#"$root"/}"
grep -qF -e "$guide/AGENTS.md" -e "$guide/CLAUDE.md" -e "$relative/AGENTS.md" -e "$relative/CLAUDE.md" "$transcript" && exit 0

deny "Blocked: $relative/AGENTS.md has not been read in this session, and it holds the rules for ${file#"$root"/} (root AGENTS.md: rules for each part live in the AGENTS.md of its folder)." \
  "Read $relative/AGENTS.md first, then make the change following it. To change the rules themselves, edit .apm/instructions/."
