#!/usr/bin/env bash
# PreToolUse (Bash): the git rules of the `sdlc` and `ship` skills.
#   deny: force push, pushing another branch, tags, `--no-verify`, `git add -f/-A/.`, `commit -a`, amend after push,
#         changing git config, a model name in a commit message
#   ask:  committing on or pushing to main (only when the owner says so)
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
case "$command" in *git*) ;; *) exit 0 ;; esac

is_main() { case "$1" in main|master|refs/heads/main|refs/heads/master) return 0 ;; *) return 1 ;; esac; }

check_push() {
  dir="$1"; shift
  branch="$(current_branch "$dir")"
  positional=""
  for arg in "$@"; do
    case "$arg" in
      -f|--force|--force-with-lease*|--force-if-includes|--mirror|-d|--delete|--prune)
        deny "Blocked: \`git push $arg\` rewrites or deletes shared history (sdlc: no force push). If a push is rejected, \`git fetch origin <branch>\` and merge, then push again." ;;
      --tags|--follow-tags)
        deny "Blocked: tags are created only by the release pipeline (ship: never create tags or releases by hand)." ;;
      --all|--branches)
        deny "Blocked: push only your own branch (sdlc: never push to another branch)." ;;
      -*) ;;
      *) positional="$positional $arg" ;;
    esac
  done
  set -f
  # shellcheck disable=SC2086 # the positional arguments are plain words
  set -- $positional
  set +f
  [ $# -gt 1 ] && shift || set --   # drop the remote
  [ $# -gt 0 ] || set -- "$branch"
  for refspec in "$@"; do
    case "$refspec" in
      +*) deny "Blocked: \`+$refspec\` is a force push (sdlc: no force push)." ;;
      :*) deny "Blocked: \`$refspec\` deletes a remote branch." ;;
    esac
    destination="${refspec#*:}"
    case "$destination" in
      refs/tags/*|v[0-9]*) deny "Blocked: tags are created only by the release pipeline (ship)." ;;
    esac
    if is_main "$destination"; then
      ask_reason="Push to main: a merge to main deploys and releases. The sdlc skill allows it only when the owner says so."
      continue
    fi
    destination="${destination#refs/heads/}"
    [ "$destination" = HEAD ] && destination="$branch"
    [ -z "$branch" ] || [ "$destination" = "$branch" ] ||
      deny "Blocked: push only the branch you work on ($branch), not $destination (sdlc: never push to another branch)."
  done
}

check_commit() {
  dir="$1"; shift
  for arg in "$@"; do
    case "$arg" in
      --no-verify|-n) deny "Blocked: \`--no-verify\` skips the checks (sdlc: do not bypass the hooks)." ;;
      --amend)
        if git -C "$dir" rev-parse --abbrev-ref '@{u}' >/dev/null 2>&1 && git -C "$dir" merge-base --is-ancestor HEAD '@{u}' 2>/dev/null; then
          deny "Blocked: HEAD is already pushed; amending it rewrites shared history (sdlc). Make a new commit instead."
        fi ;;
      --all) deny "Blocked: \`git commit --all\` stages every change. Stage files by name after reading \`git status\` (sdlc)." ;;
      --*) ;;
      # A cluster of short flags with `a` (`-am`) stages every change too.
      -*a*) case "$arg" in -*[!A-Za-z]*) ;; *) deny "Blocked: \`git commit $arg\` stages every change. Stage files by name after reading \`git status\` (sdlc)." ;; esac ;;
    esac
  done
  if mentions_model_name "$command"; then
    deny "Blocked: the commit message names a model. Only the attribution trailers the session gives may (sdlc: never put a model name anywhere else)."
  fi
  if is_main "$(current_branch "$dir")"; then
    ask_reason="Commit on main: the sdlc skill allows it only when the owner says so; work on the session's branch otherwise."
  fi
}

check_add() {
  for arg in "$@"; do
    case "$arg" in
      -f|--force) deny "Blocked: \`git add -f\` adds an ignored file; ignored files must never be committed (sdlc)." ;;
      -A|--all|-u|--update|.|./|:/|'*') deny "Blocked: \`git add $arg\` stages everything. Stage files by name after reading \`git status\` (sdlc)." ;;
    esac
  done
}

check_config() {
  names=0
  for arg in "$@"; do
    case "$arg" in
      --get|--get-all|--get-regexp|--list|-l|--show-origin|--show-scope) return 0 ;;
      --global|--local|--system|--worktree|--file|-f) ;;
      -*) deny "Blocked: \`git config $arg\` changes git config (sdlc: do not change git config)." ;;
      *) names=$((names + 1)) ;;
    esac
  done
  [ "$names" -le 1 ] || deny "Blocked: changing git config (sdlc: do not change git config; the author is the configured identity)."
}

check_tag() {
  for arg in "$@"; do
    case "$arg" in
      -l|--list|--contains|--no-contains|--points-at|--merged|--no-merged|--sort=*|-n*|--format=*) return 0 ;;
    esac
  done
  [ $# -eq 0 ] || deny "Blocked: tags are created only by the release pipeline (ship: never create tags or releases by hand)."
}

# deny exits at once; an ask waits for the end, so a later deny in the same command still wins.
git_invocations "$command" | {
  ask_reason=""
  while read -r dir subcommand args; do
    set -f
    # shellcheck disable=SC2086 # plain words: quoted text is already blanked
    set -- $args
    set +f
    case "$subcommand" in
      push) check_push "$dir" "$@" ;;
      commit) check_commit "$dir" "$@" ;;
      add) check_add "$@" ;;
      config) check_config "$@" ;;
      tag) check_tag "$@" ;;
    esac
  done
  [ -z "$ask_reason" ] || ask "$ask_reason"
}
