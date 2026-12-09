#!/usr/bin/env bash
# PreToolUse (Edit, Write): before changing a file, Claude has read the rules of its folder (root CLAUDE.md: "Rules for each
# part live in the CLAUDE.md of its folder"; sdlc, Orient). The nearest CLAUDE.md above the file, below the root, must appear
# in the session transcript (Claude Code loads it when a file of that folder is read). Files outside the project are not checked.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

file="$(hook_field tool_input.file_path)"
transcript="$(hook_field transcript_path)"
[ -n "$file" ] && [ -r "$transcript" ] || exit 0
root="$(CDPATH='' cd -- "$HOOKS_DIR/../.." && pwd)"
case "$file" in "$root"/*) ;; *) exit 0 ;; esac

dir="$(dirname -- "$file")"
guide=""
while [ "$dir" != "$root" ] && [ "${#dir}" -gt "${#root}" ]; do
  [ -f "$dir/CLAUDE.md" ] && { guide="$dir/CLAUDE.md"; break; }
  dir="$(dirname -- "$dir")"
done
[ -n "$guide" ] || exit 0
relative="${guide#"$root"/}"
grep -qF -e "$guide" -e "$relative" "$transcript" && exit 0

deny "Blocked: $relative has not been read in this session, and it holds the rules for ${file#"$root"/} (root CLAUDE.md: rules for each part live in the CLAUDE.md of its folder)." \
  "Read $relative first, then make the change following it."
