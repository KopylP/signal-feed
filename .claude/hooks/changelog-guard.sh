#!/usr/bin/env bash
# PreToolUse (Bash): blocks `git commit` when the changelog breaks the `write-changelog` skill.
#   - the staged CHANGELOG.md must pass validate.sh (headings, categories, the templates of new sections);
#   - a branch that changes code (src/, prompts/, infra/, package versions) must add a section, unless the commit
#     message says why not with a `No-changelog: <reason>` trailer (internal only: refactoring, tests, CI, docs).
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
root="$(git -C "$dir" rev-parse --show-toplevel 2>/dev/null)" || exit 0
cd "$root" || exit 0

staged="$(git diff --cached --name-only)"
base="$(git show origin/main:CHANGELOG.md 2>/dev/null || true)"
validate=".claude/skills/write-changelog/scripts/validate.sh"

if printf '%s\n' "$staged" | grep -qx 'CHANGELOG.md'; then
  work="$(mktemp -d)"
  trap 'rm -rf "$work"' EXIT
  git show :CHANGELOG.md > "$work/staged.md"
  printf '%s\n' "$base" > "$work/main.md"
  if ! errors="$(bash "$validate" "$work/staged.md" "$work/main.md")"; then
    deny "Blocked: CHANGELOG.md breaks the write-changelog skill:" "$errors" \
      "Fix the section (templates: .claude/skills/write-changelog/SKILL.md), stage it and commit again."
  fi
fi

printf '%s\n' "$staged" | grep -qE '^(src|prompts|infra)/|^Directory\.Packages\.props$' || exit 0
# The trailer may open a line of the message or a `-m` argument of its own.
printf '%s\n' "$command" | grep -qiE "(^|[[:space:]\"'])No-changelog:[[:space:]]*[^[:space:]\"']" && exit 0

if [ -z "$base" ]; then
  echo "changelog-guard: origin/main is not fetched, so a missing changelog section cannot be detected" >&2
  exit 0
fi

pending_words() { sed -n 's/^## \[\([a-z]*\)\] - .*/\1/p'; }
main_words="$(printf '%s\n' "$base" | pending_words)"
# grep takes the newline-separated words of main as one pattern each.
new_words="$(git show :CHANGELOG.md 2>/dev/null | pending_words | grep -vxF -e "$main_words" -e '' || true)"

[ -n "$new_words" ] || deny "Blocked: this branch changes code but adds no CHANGELOG.md section." \
  "If an operator could notice the change (behavior, a contract, a setting, a fix, a dependency), add one section with the write-changelog skill" \
  "(word: bash .claude/skills/write-changelog/scripts/new-word.sh) and stage it." \
  "If it is internal only (refactoring, tests, CI, formatting, docs), add the trailer \`No-changelog: <reason>\` to the commit message and say so in the PR."
exit 0
