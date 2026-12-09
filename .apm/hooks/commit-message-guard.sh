#!/usr/bin/env bash
# PreToolUse (Bash): a commit message follows sdlc, Commit: English, imperative mood, a subject up to 72 characters with no
# trailing period that names what changed, and a blank line before the body. A message from a file or the editor is not read.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
[ -n "$(commit_dir "$command")" ] || exit 0
message="$(commit_message "$command")"
[ -n "$message" ] || exit 0

subject="$(printf '%s\n' "$message" | sed -n '1p')"
problems="$(subject_problems "$subject")"
if [ "$(printf '%s\n' "$message" | wc -l)" -gt 1 ] && [ -n "$(printf '%s\n' "$message" | sed -n '2p')" ]; then
  problems="$problems
- no blank line between the subject and the body"
fi
body_language="$(printf '%s\n' "$message" | sed '1d' | grep -viE '^[[:space:]]*(Co-Authored-By|Claude-Session):' || true)"
body_language="$(english_problems "$body_language")"
[ -z "$body_language" ] || problems="$problems
$(printf '%s\n' "$body_language" | sed 's/^/- not English in the body: /')"

problems="$(printf '%s\n' "$problems" | sed '/^$/d')"
[ -n "$problems" ] || exit 0
deny "Blocked: the commit message breaks the sdlc skill (Commit: \"English, imperative mood, subject up to about 72 characters, no trailing period\"):" \
  "Subject: $subject" "$problems" \
  "Rewrite it, for example \"Add alert quiet hours\", with the why in a body after a blank line. Ukrainian is only for text a Telegram reader sees (quote it in «»)."
