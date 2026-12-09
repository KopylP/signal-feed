#!/usr/bin/env bash
# PreToolUse (Bash): a pull request follows sdlc, Pull request: the title is the release note (squash merge), in the
# imperative, English, with no ticket numbers; the description lists the manual steps from the branch's new `Setup required`
# entries, and a branch that changes code without a changelog section says so ("no changelog: ...", write-changelog).
# Reads `gh pr create --title/--body/--body-file` and `gh api .../pulls -f title= -f body=`; a part it cannot read is not checked.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
case "$command" in *gh*) ;; *) exit 0 ;; esac
kind="$(invocations_of gh "$command" | awk '
  $1 == "pr" && $2 == "create" { print "cli"; exit }
  $1 == "api" && / [^ ]*\/pulls( |$)/ && / (-f|-F|--field|--raw-field) / { print "api"; exit }')"
[ -n "$kind" ] || exit 0
cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0

if [ "$kind" = cli ]; then
  title="$(option_values "$command" "--title -t")"
  body="$(option_values "$command" "--body -b" "--body-file -F")"
  file="$(option_values "$command" "--body-file -F")"
  [ -n "$body" ] || { [ -n "$file" ] && [ "$file" != "-" ] && [ -r "$file" ] && body="$(cat "$file")"; }
else
  title="$(option_values "$command" "-f -F --field --raw-field" "" title)"
  body="$(option_values "$command" "-f -F --field --raw-field" "" body)"
fi

problems=""
if [ -n "$title" ]; then
  problems="$(subject_problems "$title")"
  printf '%s\n' "$title" | grep -qE '#[0-9]+|^\[[^]]*\]' &&
    problems="$problems
- a ticket number or a [tag]: the title is a release note (\"no ticket numbers\")"
fi

if [ -n "$body" ]; then
  old="$(git show origin/main:CHANGELOG.md 2>/dev/null | sed -n 's/^## \[\([^]]*\)\].*/\1/p' | tr '\n' ' ')"
  section="$(git show HEAD:CHANGELOG.md 2>/dev/null | awk -v old="$old" '
    BEGIN { split(old, list, " "); for (k in list) OLD[list[k]] = 1 }
    /^## / { name = $0; sub(/^## \[/, "", name); sub(/\].*/, "", name); fresh = !(name in OLD); if (fresh) print "SECTION"; category = ""; next }
    /^### / { category = substr($0, 5); next }
    fresh && category == "Setup required" && /^- \*\*/ { entry = $0; sub(/^- \*\*/, "", entry); sub(/\*\*.*/, "", entry); gsub(/`/, "", entry); print entry }')"
  steps="$(printf '%s\n' "$section" | grep -vx 'SECTION' | while IFS= read -r entry; do
    [ -n "$entry" ] && ! printf '%s\n' "$body" | grep -qF "$entry" && echo "- the description does not name the Setup required step \"$entry\""
  done)"
  [ -z "$steps" ] || problems="$problems
$steps"
  if ! printf '%s\n' "$section" | grep -qx 'SECTION' &&
    git diff --name-only origin/main...HEAD 2>/dev/null | grep -qE '^(src|prompts|infra)/|^Directory\.Packages\.props$' &&
    ! printf '%s\n' "$body" | grep -qi 'no changelog'; then
    problems="$problems
- the branch changes code with no changelog section, and the description does not say \"no changelog: <reason>\""
  fi
fi

problems="$(printf '%s\n' "$problems" | sed '/^$/d')"
[ -n "$problems" ] || exit 0
deny "Blocked: the pull request breaks the sdlc skill (Pull request: \"The title is the release note ... in the imperative, with no ticket numbers\"; the description lists the manual steps from Setup required):" \
  ${title:+"Title: $title"} "$problems" \
  "Fix the title or the description and open it again."
