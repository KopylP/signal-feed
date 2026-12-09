# Shared helpers for the PreToolUse guards. Source it first: it reads the hook input from stdin once.
# A guard ends with `deny` (blocks the call, the reason goes to Claude), `ask` (the user confirms) or by exiting 0.

HOOKS_DIR="$(CDPATH='' cd -- "$(dirname -- "$0")" && pwd)"
HOOK_INPUT="$(cat)"

# Prints a field of the hook input by dotted path (`tool_input.command`), or nothing.
hook_field() {
  printf '%s' "$HOOK_INPUT" | python3 -c '
import json, sys
value = json.load(sys.stdin)
for key in sys.argv[1].split("."):
    value = value.get(key) if isinstance(value, dict) else None
print("" if value is None else value, end="")' "$1" 2>/dev/null
}

deny() {
  printf '%s\n' "$@" >&2
  exit 2
}

ask() {
  python3 -c '
import json, sys
print(json.dumps({"hookSpecificOutput": {"hookEventName": "PreToolUse", "permissionDecision": "ask", "permissionDecisionReason": sys.argv[1]}}))' "$*"
  exit 0
}

# Splits a shell command into simple commands, one per line, without redirections, leading assignments and wrappers (`env`, `sudo`).
# Quoted text and heredoc bodies are blanked, so a commit message that mentions `git push` is never read as a command.
simple_commands() {
  printf '%s\n' "$1" | awk -f "$HOOKS_DIR/lib/blank-quotes.awk" | sed -E \
    -e 's/[0-9]*>&[0-9-]+//g' \
    -e 's/&>>?[[:space:]]*[^[:space:];|&()]+//g' \
    -e 's/[0-9]*(>>?|>\||<<?<?-?)[[:space:]]*[^[:space:];|&()]*//g' |
    tr ';|&()`' '\n\n\n\n\n\n' | awk '
    {
      while (NF > 0 && ($1 ~ /^[A-Za-z_][A-Za-z0-9_]*=/ || $1 == "sudo" || $1 == "env" || $1 == "command" || $1 == "time" || $1 == "nohup")) {
        $1 = ""
        $0 = $0
      }
      if (NF > 0) { $1 = $1; print }
    }'
}

# Prints one line per git invocation: `<dir> <subcommand> <args...>`, where <dir> is the `-C` directory or `.`.
git_invocations() {
  simple_commands "$1" | awk '
    $1 == "git" {
      dir = "."; i = 2
      while (i <= NF) {
        if ($i == "-C") { dir = $(i + 1); i += 2 }
        else if ($i == "-c") i += 2
        else if ($i ~ /^-/) i++
        else break
      }
      if (i > NF) next
      line = dir
      for (j = i; j <= NF; j++) line = line " " $j
      print line
    }'
}

# Prints the arguments of every invocation of a program (`gh`, `az`, `terraform`), one invocation per line.
invocations_of() {
  simple_commands "$2" | awk -v program="$1" '
    { name = $1; sub(/.*\//, "", name) }
    name == program { $1 = ""; sub(/^ /, ""); print }'
}

# Prints the directory of the first `git commit` in the command, or nothing when there is none.
commit_dir() {
  git_invocations "$1" | awk '$2 == "commit" { print $1; exit }'
}

# Prints the current branch of a repository directory.
current_branch() {
  git -C "$1" symbolic-ref --quiet --short HEAD 2>/dev/null
}

# True when the text names a Claude model outside the attribution trailers (sdlc: never put a model name anywhere else).
mentions_model_name() {
  printf '%s\n' "$1" | grep -viE '^[[:space:]]*(Co-Authored-By|Claude-Session):' | grep -qiE 'claude[ -](opus|sonnet|haiku|fable)'
}

# True when the command's commit message carries the trailer, for example `No-changelog: <reason>`.
# The trailer may open a line of the message or a `-m` argument of its own, and needs a reason.
has_trailer() {
  printf '%s\n' "$2" | grep -qiE "(^|[[:space:]\"'])$1:[[:space:]]*[^[:space:]\"']"
}

# Adds context for Claude without blocking (for example, a check that could not run).
note() {
  python3 -c '
import json, sys
print(json.dumps({"hookSpecificOutput": {"hookEventName": sys.argv[1], "additionalContext": sys.argv[2]}}))' "$(hook_field hook_event_name)" "$*"
  exit 0
}

# Prints the staged files of the repository in the current directory, optionally filtered by `--diff-filter`.
staged_files() {
  git diff --cached --name-only ${1:+--diff-filter=$1}
}
