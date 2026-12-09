#!/usr/bin/env bash
# PreToolUse (Edit|Write): never rewrite the Decision of an accepted or superseded ADR (write-adr skill, root AGENTS.md).
# The status line, `Updates` and the other sections stay editable; a changed decision is a new ADR that supersedes the old one.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

file="$(hook_field tool_input.file_path)"
case "$file" in */docs/adr/[0-9][0-9][0-9][0-9]-*.md|docs/adr/[0-9][0-9][0-9][0-9]-*.md) ;; *) exit 0 ;; esac
[ -f "$file" ] || exit 0
grep -qE '^- Status: (Accepted|Superseded)' "$file" || exit 0

reason="Blocked: $(basename -- "$file") is accepted, so its Decision is never rewritten (write-adr).
Write a new ADR that supersedes it, then change only the old one's status line and add a dated line under \`Updates\`."

# Prints the Decision section: from `## Decision` up to the next `## ` heading.
decision_of() { awk '/^## / { inside = ($0 ~ /^## Decision[[:space:]]*$/) } inside'; }

case "$(hook_field tool_name)" in
  Write)
    [ "$(decision_of < "$file")" = "$(hook_field tool_input.content | decision_of)" ] || deny "$reason" ;;
  Edit)
    # The edit touches the Decision when the replaced text overlaps it.
    OLD_TEXT="$(hook_field tool_input.old_string)" awk '
      BEGIN { RS = "\001" }
      {
        start = index($0, "\n## Decision")
        if (!start) exit 1
        rest = substr($0, start + 1)
        next_heading = index(substr(rest, 4), "\n## ")
        end = next_heading ? start + 3 + next_heading : length($0)
        at = index($0, ENVIRON["OLD_TEXT"])
        exit !(at && at <= end && at + length(ENVIRON["OLD_TEXT"]) > start + 1)
      }' "$file" && deny "$reason" ;;
esac
exit 0
