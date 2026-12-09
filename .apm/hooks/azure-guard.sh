#!/usr/bin/env bash
# PreToolUse (Bash): the Azure rules of `check-before-pr`, `triage-deploy-failure`, `infra/AGENTS.md` and the security rules.
#   deny: Terraform beyond fmt/validate/init -backend=false (plan and apply need Azure; apply is the manual `infra` workflow),
#         reading secret values or storage keys
#   ask:  any `az` command that changes something (triage stays read-only until the cause is known; fix through infra)
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
case "$command" in *terraform*|*az*) ;; *) exit 0 ;; esac

check_terraform() {
  while [ $# -gt 0 ]; do case "$1" in -*) shift ;; *) break ;; esac; done   # -chdir=... and other global options
  subcommand="${1:-}"
  case "$subcommand" in
    fmt|validate|version|providers|output|show|graph|console|"") ;;
    init)
      case " $* " in
        *" -backend=false "*) ;;
        *) deny "Blocked: \`terraform init\` connects to the state in Azure. Use \`terraform init -backend=false\` for fmt and validate (root AGENTS.md, Commands)." ;;
      esac ;;
    *) deny "Blocked: \`terraform $subcommand\` needs Azure. Do not run plan or apply: applying is the manual \`infra\` workflow from main, and \`infra/platform/\` is applied by the Owner (check-before-pr, infra/AGENTS.md)." ;;
  esac
}

check_az() {
  words=" $* "
  case "$words" in
    *" keyvault secret show "*|*" keyvault secret download "*|*" keyvault key download "*|*" keys list "*|*" list-keys "*|*" connection-string show "*|*" --show-secrets "*)
      deny "Blocked: this prints a secret value or a key. Secrets never leave Key Vault and the storage keys are off (src/PostAgent.Core/AGENTS.md, infra/AGENTS.md)." ;;
  esac
  for word in "$@"; do
    case "$word" in
      create|delete|update|set|add|remove|restart|start|stop|import|purge|recover|assign|deploy|upload|sync|swap|apply|reset|rotate|renew|regenerate|invoke|run|clear|put|move|copy|lock|unlock|cancel)
        ask_reason="\`az ... $word\` changes Azure. Triage stays read-only until the cause is known, and a fix goes through the \`infra\` workflow (triage-deploy-failure). Confirm with the owner."
        return ;;
    esac
  done
}

{
  invocations_of terraform "$command" | sed 's/^/terraform /'
  invocations_of az "$command" | sed 's/^/az /'
} | {
  ask_reason=""
  while read -r program args; do
    set -f
    # shellcheck disable=SC2086 # plain words: quoted text is already blanked
    set -- $args
    set +f
    case "$program" in
      terraform) check_terraform "$@" ;;
      az) check_az "$@" ;;
    esac
  done
  [ -z "$ask_reason" ] || ask "$ask_reason"
}
