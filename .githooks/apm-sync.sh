#!/usr/bin/env bash
# Regenerates what APM writes from the sources in .apm/ and apm.yml (ADR-0028): `apm compile` writes AGENTS.md and the CLAUDE.md
# that imports it in each folder, then `apm install` writes .claude/skills/, .claude/hooks/, the hooks in .claude/settings.json and
# apm.lock.yaml. Compile goes first: install keeps an instruction in .claude/rules/ until a compiled AGENTS.md carries it.
# Used by the git hooks next to it; run it by hand after editing .apm/ when the hooks are not enabled.
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1

locked="$(sed -n 's/^apm_version: *//p' apm.lock.yaml 2>/dev/null | tr -d "'\"")"
if ! command -v apm > /dev/null 2>&1; then
  echo "apm-sync: APM is not installed. Install it with: pip install apm-cli==${locked:-<version in apm.lock.yaml>}" >&2
  exit 1
fi
installed="$(apm --version 2>/dev/null | awk '{ print $NF }')"
if [ -n "$locked" ] && [ "$installed" != "$locked" ]; then
  echo "apm-sync: APM $installed is installed, apm.lock.yaml was written by $locked; the output can differ. Install it with: pip install apm-cli==$locked" >&2
fi

log="$(mktemp)"
trap 'rm -f "$log"' EXIT
for step in compile install; do
  if ! apm "$step" > "$log" 2>&1; then
    cat "$log" >&2
    echo "apm-sync: apm $step failed." >&2
    exit 1
  fi
done
