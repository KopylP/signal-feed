#!/usr/bin/env bash
# PreToolUse (Bash): a commit that changes something the docs or other files describe changes them too, in the same commit
# (sdlc, "Documentation is part of done"; the AGENTS.md of each folder). Each rule: what the staged change adds, what must be staged with it.
# A false alarm (for example a reworded property) says why with a `No-docs: <reason>` trailer.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
cd "$dir" && cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0

staged="$(staged_files)"
missing=""

# True when the staged diff of the files adds or removes a line that matches the pattern.
changes_lines() {
  pattern="$1"; shift
  git diff --cached -U0 -- "$@" | grep -E '^[+-][^+-]' | grep -qE "$pattern"
}

# Records every listed file that is not staged, with the rule that needs it.
require() {
  rule="$1"; shift
  for file in "$@"; do
    printf '%s\n' "$staged" | grep -qxF "$file" || missing="$missing
- $file ($rule)"
  done
}

options=src/PostAgent.Core/Shared/Settings/AgentOptions.cs
if changes_lines '\{ get; (set|init); \}' "$options"; then
  require "an App Setting changed in AgentOptions: src/PostAgent.Core/AGENTS.md, Settings" \
    docs/user-guide/configuration.md src/PostAgent.Functions/local.settings.json.example
fi

if changes_lines '^[+-]variable "' infra/variables.tf; then
  require "a Terraform variable changed: infra/AGENTS.md" \
    infra/terraform.tfvars.example .github/workflows/infra.yml docs/developer-guide/ci-cd.md
fi

if changes_lines '^\+.*\[Function\(' src/PostAgent.Functions; then
  require "a new function: src/PostAgent.Functions/AGENTS.md" tests/PostAgent.UnitTests/ServiceCollectionExtensionsTests.cs
fi

if changes_lines '^\+.*QueueTrigger\(' src/PostAgent.Functions; then
  require "a new queue trigger: its queue in StorageNames.TriggerQueues and in Terraform" \
    src/PostAgent.Core/Shared/Infrastructure/StorageNames.cs infra/storage.tf
fi

if staged_files A | grep -qE '^docs/adr/[0-9]{4}-.*\.md$'; then
  require "a new ADR: its row in the index (write-adr, step 5)" docs/adr/README.md
fi

# A feature folder that is new to src/PostAgent.Core or src/PostAgent.Functions.
for folder in $(staged_files A | sed -n 's#^\(src/PostAgent\.[A-Za-z]*/[A-Za-z]*\)/.*#\1#p' | sort -u); do
  git cat-file -e "HEAD:$folder" 2>/dev/null && continue
  require "a new folder $folder: the folder tree (sdlc, Documentation is part of done)" docs/developer-guide/code-structure.md
done

[ -z "$missing" ] && exit 0
has_trailer No-docs "$command" && exit 0
deny "Blocked: this commit changes what other files describe, but these are not staged with it:$missing" \
  "Update and stage them in the same commit. If the rule does not apply, add the trailer \`No-docs: <reason>\`."
