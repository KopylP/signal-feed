#!/usr/bin/env bash
# Checks CHANGELOG.md against the rules of the write-changelog skill. Run from the repository root:
#   bash .claude/skills/write-changelog/scripts/validate.sh [FILE] [BASE]
# FILE defaults to CHANGELOG.md. BASE is the changelog on main (default: `git show origin/main:CHANGELOG.md`);
# the sections it already holds are history and get only the structural checks, the others get every rule of the skill.
# Exit code 1 and one line per broken rule when the changelog is wrong.
set -eu

file="${1:-CHANGELOG.md}"
scripts_dir="$(CDPATH='' cd -- "$(dirname -- "$0")" && pwd)"

if [ $# -ge 2 ]; then
  base="$(cat -- "$2")"
else
  base="$(git show origin/main:CHANGELOG.md 2>/dev/null || true)"
fi

section_names() { sed -n 's/^## \[\([^]]*\)\].*/\1/p'; }

old="$(printf '%s\n' "$base" | section_names | tr '\n' ' ')"
have_base=0; [ -n "$base" ] && have_base=1
tags="$(git tag -l 'v*' 2>/dev/null | sed -n 's/^v[0-9.]*-\([a-z]*\)$/\1/p' | tr '\n' ' ')"

awk -v old="$old" -v have_base="$have_base" -v tags="$tags" -v today="$(date -u +%F)" -f "$scripts_dir/changelog-rules.awk" "$file"
