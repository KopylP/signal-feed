#!/usr/bin/env bash
# PreToolUse (Bash): blocks a commit that adds a phone number, an email or a Telegram chat id (check-before-pr, question 5;
# root CLAUDE.md: the repository is public). Placeholders pass: a run like 1234567 or 0000000, and reserved domains
# (example.com, .invalid, .test). No bypass: replace the value with a placeholder.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
cd "$dir" && cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0

hits="$(git diff --cached -U0 --no-color --no-ext-diff | awk '
  # True when the digits look like a placeholder rather than a real value.
  function placeholder(value,   digits) {
    digits = value
    gsub(/[^0-9]/, "", digits)
    return digits ~ /1234567|0000000|9876543/ || all_same(digits)
  }
  function all_same(digits,   k) {
    for (k = 2; k <= length(digits); k++) if (substr(digits, k, 1) != substr(digits, 1, 1)) return 0
    return 1
  }
  function report(kind, value) { print "- " file ": " kind " " value }

  /^\+\+\+ / { file = substr($0, 7); next }
  !/^\+/ { next }
  {
    line = substr($0, 2)
    rest = line
    while (match(rest, /\+[1-9][0-9 ()-]+[0-9]/)) {
      value = substr(rest, RSTART, RLENGTH); rest = substr(rest, RSTART + RLENGTH)
      digits = value; gsub(/[^0-9]/, "", digits)
      if (length(digits) >= 10 && length(digits) <= 15 && !placeholder(value)) report("phone", value)
    }
    rest = line
    while (match(rest, /[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*\.[A-Za-z][A-Za-z]+/)) {
      value = substr(rest, RSTART, RLENGTH); rest = substr(rest, RSTART + RLENGTH)
      domain = tolower(value); sub(/.*@/, "", domain)
      if (domain !~ /(^|\.)(example\.(com|org|net)|invalid|test|example|localhost|users\.noreply\.github\.com)$/ && tolower(value) != "noreply@anthropic.com")
        report("email", value)
    }
    rest = line
    while (match(rest, /-100[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]/)) {
      value = substr(rest, RSTART, RLENGTH); rest = substr(rest, RSTART + RLENGTH)
      if (!placeholder(value)) report("chat id", value)
    }
    rest = tolower(line)
    while (match(rest, /chat_?id[^0-9\n]?[^0-9\n]?[^0-9\n]?[^0-9\n]?[^0-9\n]?[^0-9\n]?-?[0-9][0-9][0-9][0-9][0-9][0-9]+/)) {
      value = substr(rest, RSTART, RLENGTH); rest = substr(rest, RSTART + RLENGTH)
      sub(/^[^0-9-]*/, "", value)
      if (!placeholder(value)) report("chat id", value)
    }
  }' | sort -u)"

[ -z "$hits" ] && exit 0
deny "Blocked: the commit adds what looks like personal data, and the repository is public (check-before-pr, question 5):" "$hits" \
  "Replace each value with a placeholder (+380671234567, someone@example.com, -1001234567890) and stage the files again."
