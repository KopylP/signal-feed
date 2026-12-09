#!/usr/bin/env bash
# PreToolUse (Bash): a commit that touches the agent configuration APM manages commits generated files that match their sources
# in .apm/ and apm.yml (ADR-0028). With the git hooks enabled (core.hooksPath .githooks) the pre-commit hook regenerates and
# stages them, so this guard only covers a clone without them, such as a cloud session.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
cd "$dir" && cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0
[ -f .githooks/lib.sh ] || exit 0
. .githooks/lib.sh

staged_files | grep -qE "$APM_MANAGED" || exit 0
[ "$(git config --get core.hooksPath)" = .githooks ] && exit 0

sync="run \`bash .githooks/apm-sync.sh\`, stage the generated files (.claude/, apm.lock.yaml, AGENTS.md, CLAUDE.md) and commit again"
if ! command -v apm > /dev/null 2>&1; then
  version="$(sed -n 's/^apm_version: *//p' apm.lock.yaml 2>/dev/null | tr -d "'\"")"
  deny "Blocked: this commit changes the agent configuration APM manages, and APM is not installed to regenerate and check it (ADR-0028)." \
    "Install it (\`pip install apm-cli==${version:-<apm_version in apm.lock.yaml>}\`), then $sync."
fi
unstaged="$(changed_generated)"
[ -z "$unstaged" ] || deny "Blocked: generated agent configuration is regenerated but not staged (ADR-0028):" "$unstaged" "Stage these files and commit again."
apm audit --ci --no-policy > /dev/null 2>&1 ||
  deny "Blocked: the generated agent configuration does not match .apm/ and apm.yml (\`apm audit --ci --no-policy\` found drift; ADR-0028)." "Edit only the sources in .apm/, then $sync."
exit 0
