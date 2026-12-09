#!/usr/bin/env bash
# Pre-PR gate: build, tests, Terraform static checks, the agent configuration, forbidden files in the diff.
# Run from the repository root. Exit code 1 if any check fails.
set -u

fail=0
step() { printf '\n== %s\n' "$1"; }

changed="$( { git diff --name-only origin/main...HEAD 2>/dev/null; git diff --name-only; git diff --cached --name-only; } | sort -u)"

step "build (warnings are errors)"
dotnet restore > /dev/null && dotnet build -c Release --no-restore -v q || fail=1

step "tests"
dotnet test -c Release --no-build -v q || fail=1

# The rules in infra/AGENTS.md and infra/CLAUDE.md are not Terraform.
if printf '%s\n' "$changed" | grep '^infra/' | grep -qvE '(^|/)(AGENTS|CLAUDE)\.md$'; then
  step "terraform fmt + validate"
  terraform -chdir=infra fmt -check -recursive || { echo "fmt: FAILED"; fail=1; }
  for layer in infra infra/platform; do
    if terraform -chdir=$layer init -backend=false -input=false > /dev/null; then
      terraform -chdir=$layer validate || fail=1
    else
      echo "$layer: init FAILED, so validate was NOT run (is registry.terraform.io reachable?)"
      fail=1
    fi
  done
else
  step "terraform (skipped: infra/ unchanged)"
fi

step "changelog rules and its script tests"
python3 .github/scripts/changelog.py validate CHANGELOG.md || fail=1
bash .claude/skills/write-changelog/scripts/validate.sh CHANGELOG.md || fail=1
(cd .github/scripts && python3 -m unittest -q) || fail=1

# The agent configuration (ADR-0028): its sources, what APM generates from them, and the git hooks that regenerate it.
if printf '%s\n' "$changed" | grep -qE '^(\.apm/|\.claude/|\.githooks/|apm\.yml$|apm\.lock\.yaml$)|(^|/)(AGENTS|CLAUDE)\.md$'; then
  step "hook tests"
  bash .apm/tests/guards.test.sh > /dev/null || { bash .apm/tests/guards.test.sh | grep FAIL; fail=1; }
  step "APM: generated files match .apm/"
  if command -v apm > /dev/null 2>&1; then
    apm audit --ci --no-policy > /dev/null 2>&1 || { echo "drift: run bash .githooks/apm-sync.sh and commit what it generates"; fail=1; }
  else
    echo "NOT run: APM is not installed (pip install apm-cli==$(sed -n 's/^apm_version: *//p' apm.lock.yaml | tr -d "'\""))"
  fi
else
  step "hook tests and APM drift (skipped: the agent configuration is unchanged)"
fi

step "forbidden files in the diff"
forbidden='(^|/)(local\.settings\.json|terraform\.tfvars|backend\.tf|crash\.log)$|\.tfstate(\.|$)|(^|/)\.terraform/|\.session$|(^|/)\.env($|\.)'
hits="$(printf '%s\n' "$changed" | grep -E "$forbidden" | grep -v '\.example$' || true)"
if [ -n "$hits" ]; then
  echo "Forbidden files changed:"; echo "$hits"; fail=1
else
  echo "none"
fi

step "result"
if [ "$fail" -eq 0 ]; then echo "PASSED"; else echo "FAILED"; fi
exit "$fail"
