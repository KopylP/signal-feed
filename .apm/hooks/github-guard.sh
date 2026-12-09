#!/usr/bin/env bash
# PreToolUse (Bash): the GitHub rules of the `sdlc` and `ship` skills, for `gh` commands and their `gh api` equivalents.
#   deny: releases and tags by hand, approving a pull request, changing GitHub Variables or Secrets, a model name in a PR
#   ask:  opening or merging a pull request, running or re-running a workflow (deploy, rollback, infra apply)
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
case "$command" in *gh*) ;; *) exit 0 ;; esac

no_release='Blocked: tags and releases are created only by the release pipeline (ship: never create tags or releases by hand).'
no_settings='Blocked: GitHub Variables and Secrets are set by the owner. List the exact names they must create (check-before-pr, question 4).'
no_approve='Blocked: never approve or merge a pull request yourself (sdlc).'
pr_create='Open a pull request: the sdlc skill opens one only when the owner asks.'
pr_merge='Merge to main: it deploys and releases. The ship skill merges only after the owner confirms.'
workflow_run='Run a workflow: a deploy, rollback or infra apply is hard to undo. The ship skill runs it only after the owner confirms.'

# Prints the HTTP method of a `gh api` call: -X wins; a field or an input file means POST; otherwise GET.
api_method() {
  method=GET
  while [ $# -gt 0 ]; do
    case "$1" in
      -X|--method) method="$(printf '%s' "${2:-GET}" | tr '[:lower:]' '[:upper:]')"; echo "$method"; return ;;
      -X*) printf '%s\n' "${1#-X}" | tr '[:lower:]' '[:upper:]'; return ;;
      --method=*) printf '%s\n' "${1#--method=}" | tr '[:lower:]' '[:upper:]'; return ;;
      -f|-F|--field|--raw-field|--input) method=POST ;;
    esac
    shift
  done
  echo "$method"
}

# Prints the endpoint of a `gh api` call: its first argument that is not an option or an option's value.
api_path() {
  while [ $# -gt 0 ]; do
    case "$1" in
      -X|--method|-f|-F|--field|--raw-field|--input|-H|--header|-q|--jq|-t|--template|--hostname|--cache|-p|--preview) shift 2 ;;
      -*) shift ;;
      *) printf '%s\n' "${1#/}"; return ;;
    esac
  done
}

check_api() {
  method="$(api_method "$@")"
  path="$(api_path "$@")"
  [ "$method" = GET ] && return 0
  case "$path" in
    */releases*|*/git/tags*|*/git/refs/tags*) deny "$no_release" ;;
    */git/refs) case "$command" in *refs/tags/*) deny "$no_release" ;; esac ;;
    */actions/variables*|*/actions/secrets*|*/environments/*/variables*|*/environments/*/secrets*) deny "$no_settings" ;;
    */pulls/*/reviews*) case "$command" in *APPROVE*) deny "$no_approve" ;; esac ;;
    */pulls/*/merge|*/auto_merge*|*/merges) ask_reason="$pr_merge" ;;
    */pulls) ask_reason="$pr_create" ;;
    */actions/workflows/*/dispatches|*/actions/runs/*/rerun*|*/actions/jobs/*/rerun) ask_reason="$workflow_run" ;;
  esac
}

invocations_of gh "$command" | {
  ask_reason=""
  while read -r group action args; do
    set -f
    # shellcheck disable=SC2086 # plain words: quoted text is already blanked
    set -- $args
    set +f
    case "$group $action" in
      "release create"|"release edit"|"release delete"|"release upload") deny "$no_release" ;;
      "variable set"|"variable delete"|"secret set"|"secret delete") deny "$no_settings" ;;
      "pr review") case " $* " in *" --approve "*|*" -a "*) deny "$no_approve" ;; esac ;;
      "pr create") ask_reason="$pr_create" ;;
      "pr merge") ask_reason="$pr_merge" ;;
      "workflow run"|"run rerun") ask_reason="$workflow_run" ;;
      api*) check_api "$action" "$@" ;;
    esac
  done
  case "$ask_reason" in
    "$pr_create") mentions_model_name "$command" &&
      deny "Blocked: the pull request names a model. Only the attribution lines the session gives may (sdlc: never put a model name in titles)." ;;
  esac
  [ -z "$ask_reason" ] || ask "$ask_reason"
}
