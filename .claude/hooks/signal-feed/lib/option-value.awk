# Prints the value of a command-line option in a shell command, with quotes removed and `"$(cat <<'EOF' ... EOF)"`
# replaced by the heredoc body. Portable awk: no gawk extensions. Variables:
#   names  space-separated option names (`-m --message`); `--name=value` counts too
#   key    optional: the value must start with `key=` and is printed without it (`-f title=...`)
#   stdin  space-separated option names whose value `-` means "the heredoc on stdin" (`-F --file --body-file`)
# Every value found is printed, separated by a blank line (several `-m` make one message).
BEGIN { RS = "\001" }

function next_line(i,   eol) { eol = index(substr(text, i), "\n"); return eol ? i + eol : n + 1 }

# i is at "<<". Sets DELIM and returns the index just after it.
function read_delimiter(i) {
  i += 2
  if (substr(text, i, 1) == "-") i++
  while (substr(text, i, 1) == " ") i++
  DELIM = ""
  while (i <= n && substr(text, i, 1) ~ /[A-Za-z0-9_'"]/) { DELIM = DELIM substr(text, i, 1); i++ }
  gsub(/['"]/, "", DELIM)
  return i
}

# i is at the start of a heredoc body. Sets BODY and returns the index after the delimiter line.
function read_body(i,   line, start) {
  BODY = ""
  while (i <= n) {
    start = i
    i = next_line(i)
    line = substr(text, start, i - start); sub(/\n$/, "", line)
    if (line == DELIM) return i
    BODY = BODY (BODY == "" ? "" : "\n") line
  }
  return i
}

# i is just after "$(". Appends the value of the substitution to WORD and returns the index after ")".
function substitution(i,   depth, c, start) {
  start = i
  while (substr(text, i, 1) == " ") i++
  if (substr(text, i, 4) == "cat " ) {
    i += 4
    while (substr(text, i, 1) == " ") i++
    if (substr(text, i, 2) == "<<") {
      i = read_delimiter(i)
      i = read_body(next_line(i))
      WORD = WORD BODY
      while (i <= n && substr(text, i, 1) != ")") i++
      return i + 1
    }
  }
  depth = 1; i = start
  while (i <= n && depth > 0) {
    c = substr(text, i, 1)
    if (c == "(") depth++
    else if (c == ")") depth--
    if (depth > 0) WORD = WORD c
    i++
  }
  return i
}

function end_word() { if (IN_WORD) { WORDS[++count] = WORD } WORD = ""; IN_WORD = 0 }

{
  text = $0; n = length(text); i = 1; count = 0; WORD = ""; IN_WORD = 0; STDIN_BODY = ""
  while (i <= n) {
    c = substr(text, i, 1)
    if (c == " " || c == "\t" || c == "\n" || c == ";" || c == "|" || c == "&" || c == ")" || c == "(") { end_word(); i++; continue }
    IN_WORD = 1
    if (c == "\\") { WORD = WORD substr(text, i + 1, 1); i += 2 }
    else if (c == "'") { end = index(substr(text, i + 1), "'"); WORD = WORD substr(text, i + 1, end - 1); i += end + 1 }
    else if (c == "\"") {
      i++
      while (i <= n && substr(text, i, 1) != "\"") {
        c = substr(text, i, 1)
        if (c == "\\" && substr(text, i + 1, 1) ~ /["\\$`]/) { WORD = WORD substr(text, i + 1, 1); i += 2 }
        else if (substr(text, i, 2) == "$(") i = substitution(i + 2)
        else { WORD = WORD c; i++ }
      }
      i++
    }
    else if (substr(text, i, 2) == "<<" && substr(text, i, 3) != "<<<") {
      end_word()
      i = read_delimiter(i)
      i = read_body(next_line(i))
      if (STDIN_BODY == "") STDIN_BODY = BODY
    }
    else { WORD = WORD c; i++ }
  }
  end_word()

  split(names, list, " "); for (k in list) NAME[list[k]] = 1
  split(stdin, list, " "); for (k in list) FROM_STDIN[list[k]] = 1
  out = ""
  for (k = 1; k <= count; k++) {
    w = WORDS[k]; value = ""; found = 0
    if (w in NAME || w in FROM_STDIN) { if (k < count) { value = WORDS[k + 1]; found = 1; option = w } }
    else if (index(w, "=") && substr(w, 1, 2) == "--") {
      option = substr(w, 1, index(w, "=") - 1)
      if (option in NAME || option in FROM_STDIN) { value = substr(w, index(w, "=") + 1); found = 1 }
    }
    if (!found) continue
    if (option in FROM_STDIN && value == "-") value = STDIN_BODY
    else if (!(option in NAME)) continue
    if (key != "") { if (index(value, key "=") != 1) continue; value = substr(value, length(key) + 2) }
    out = out (out == "" ? "" : "\n\n") value
  }
  printf "%s", out
}
