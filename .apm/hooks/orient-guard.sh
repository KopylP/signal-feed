#!/usr/bin/env bash
# PreToolUse (Edit, Write): before changing a file, Claude has read the rules of its folder (root AGENTS.md: "Rules for each
# part live in the AGENTS.md of its folder"; sdlc, Orient). The nearest AGENTS.md (or CLAUDE.md, which imports it) above the file,
# below the root, must have been read in this session. Before a C# file, docs/developer-guide/code-conventions.md must have been read too.
# Once per session is enough: the transcript keeps the whole session. Only a real read counts, a tool call with the absolute path
# or Claude Code loading the file ("Contents of <path>"), never a mention such as this guard's own message.
# Files outside the project are not checked. APM deploys this script under .claude/hooks/, so the root comes from Claude Code.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

# was_read <absolute path>...: one of the files was read or loaded in this session.
was_read() {
  for path in "$@"; do
    grep -qF -e "\"file_path\":\"$path\"" -e "\"file_path\": \"$path\"" -e "Contents of $path" "$transcript" && return 0
  done
  return 1
}

file="$(hook_field tool_input.file_path)"
transcript="$(hook_field transcript_path)"
[ -n "$file" ] && [ -r "$transcript" ] || exit 0
root="${CLAUDE_PROJECT_DIR:-$(git rev-parse --show-toplevel 2>/dev/null)}"
[ -n "$root" ] || exit 0
root="$(CDPATH='' cd -- "$root" && pwd)"
case "$file" in "$root"/*) ;; *) exit 0 ;; esac

# Code is written by the conventions (root AGENTS.md: read docs/developer-guide/code-conventions.md before writing code).
conventions=docs/developer-guide/code-conventions.md
case "${file#"$root"/}" in
  *.cs)
    if [ -f "$root/$conventions" ] && ! was_read "$root/$conventions"; then
      deny "Blocked: $conventions has not been read in this session, and C# code is written by it (root AGENTS.md, Code conventions)." \
        "Read $conventions with the Read tool (once a session is enough), then make the change following it."
    fi
    ;;
esac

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
was_read "$guide/AGENTS.md" "$guide/CLAUDE.md" && exit 0

deny "Blocked: $relative/AGENTS.md has not been read in this session, and it holds the rules for ${file#"$root"/} (root AGENTS.md: rules for each part live in the AGENTS.md of its folder)." \
  "Read $relative/AGENTS.md with the Read tool first, then make the change following it. To change the rules themselves, edit .apm/instructions/."
