#!/usr/bin/env bash
# PreToolUse (Bash): blocks `git commit` while a staged C# or Terraform file is not formatted (.editorconfig, `terraform fmt`).
# Checks only the staged files, so it stays fast: `dotnet format whitespace --folder` needs no build.
# The build job still runs the full `dotnet format` (style and analyzers) and fixes it on a pull request.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
root="$(git -C "$dir" rev-parse --show-toplevel 2>/dev/null)" || exit 0
cd "$root" || exit 0

staged_with() { git diff --cached --name-only --diff-filter=ACMR | grep -E "$1" || true; }
cs_files="$(staged_with '\.cs$')"
tf_files="$(staged_with '\.tf$')"
problems=""

if [ -n "$cs_files" ]; then
  if command -v dotnet >/dev/null 2>&1; then
    # shellcheck disable=SC2086 # one argument per file; repository paths have no spaces
    dotnet format whitespace --folder --verify-no-changes --include $cs_files >/dev/null 2>&1 ||
      problems="$problems
C#: dotnet format whitespace --folder --include $(echo $cs_files)"
  else
    echo "format-guard: dotnet is not installed, C# formatting was not checked" >&2
  fi
fi

if [ -n "$tf_files" ]; then
  if command -v terraform >/dev/null 2>&1; then
    # shellcheck disable=SC2086
    unformatted="$(terraform fmt -check -list=true $tf_files 2>/dev/null)" ||
      problems="$problems
Terraform: terraform fmt $(echo $unformatted)"
  else
    echo "format-guard: terraform is not installed, Terraform formatting was not checked" >&2
  fi
fi

[ -z "$problems" ] || deny "Blocked: staged files are not formatted. Run, then stage them again:$problems"
exit 0
