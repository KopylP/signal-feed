#!/usr/bin/env bash
# PreToolUse (Bash): blocks opening a pull request that merges a required setting together with the code that needs it
# (ship, "Before merging", step 2: a single PR with both deploys the code first and the app fails to start).
# It fires when the branch's new changelog section has a `required` Setup required entry kept in Azure or GitHub
# (App Setting, Key Vault, Terraform or GitHub Variable) and the branch changes both infra/ and files that run the pipeline.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
case "$command" in *gh*) ;; *) exit 0 ;; esac
invocations_of gh "$command" | awk '
  $1 == "pr" && $2 == "create" { found = 1 }
  $1 == "api" && / [^ ]*\/pulls( |$)/ && / (-X|--method) POST| (-f|-F|--field|--raw-field) / { found = 1 }
  END { exit !found }' || exit 0
cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0

changed="$(git diff --name-only origin/main...HEAD 2>/dev/null)" || exit 0
printf '%s\n' "$changed" | grep -q '^infra/' || exit 0
# The pipeline skips docs/**, README.md, CHANGELOG.md, AGENTS.md and CLAUDE.md files, the agent configuration and infra/** (ship, Merge).
printf '%s\n' "$changed" | grep -vqE '^(docs/|README\.md$|CHANGELOG\.md$|(.*/)?(AGENTS|CLAUDE)\.md$|\.claude/|\.apm/|\.githooks/|apm\.yml$|apm\.lock\.yaml$|infra/)' || exit 0

old="$(git show origin/main:CHANGELOG.md 2>/dev/null | sed -n 's/^## \[\([^]]*\)\].*/\1/p' | tr '\n' ' ')"
required="$(git show HEAD:CHANGELOG.md 2>/dev/null | awk -v old="$old" '
  BEGIN { split(old, list, " "); for (k in list) OLD[list[k]] = 1 }
  /^## / { name = $0; sub(/^## \[/, "", name); sub(/\].*/, "", name); fresh = !(name in OLD); category = ""; next }
  /^### / { category = substr($0, 5); next }
  !fresh || category != "Setup required" { next }
  /^- \*\*/ { entry = ""; if ($0 ~ /\*\*: required/) { entry = $0; sub(/^- /, "", entry); sub(/: required.*/, "", entry) } next }
  entry != "" && /^[ \t]+- Where:/ && /App Setting|Key Vault|Terraform|GitHub Variable|TF_/ { print "- " entry ": " substr($0, index($0, "Where:")) }')"
[ -n "$required" ] || exit 0

deny "Blocked: this branch merges a required setting together with the code that needs it:" "$required" \
  "Merged in one pull request, the code deploys first and the app fails to start (ship, Before merging, step 2)." \
  "Split it: the infra/ part first (it runs no pipeline), then the \`infra\` workflow and the secrets, then the code."
