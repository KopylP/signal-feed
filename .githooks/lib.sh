# Shared by the git hooks in this folder. Source it from the repository root.

# What APM reads (the sources) and what it writes (committed so a fresh clone and a cloud session work without APM).
APM_SOURCES='^(\.apm/|apm\.yml$)'
APM_MANAGED='^(\.apm/|apm\.yml$|apm\.lock\.yaml$|\.claude/(skills|hooks|rules)/|\.claude/(settings|apm-hooks)\.json$|(.*/)?(AGENTS|CLAUDE)\.md$)'
APM_GENERATED=".claude/skills .claude/hooks .claude/rules .claude/settings.json .claude/apm-hooks.json apm.lock.yaml :(glob)**/AGENTS.md :(glob)**/CLAUDE.md"

# Prints the generated files that differ from the index: changed, deleted or new. Unlike `git add`, `git ls-files`
# does not fail on a pathspec that matches nothing (such as .claude/rules when no instruction is left there).
changed_generated() {
  set -f # the pathspecs are split, not expanded by the shell
  # shellcheck disable=SC2086
  git ls-files --modified --deleted --others --exclude-standard -- $APM_GENERATED | sort -u
  set +f
}

# Runs apm-sync.sh after a checkout or a merge that changed the APM sources; never fails the git command.
sync_after_change() {
  printf '%s\n' "$1" | grep -qE "$APM_SOURCES" || return 0
  echo "APM sources changed: regenerating the agent configuration (.githooks/apm-sync.sh)"
  bash .githooks/apm-sync.sh || echo "Run 'bash .githooks/apm-sync.sh' once APM is installed." >&2
  return 0
}
