# Reads a shell command and prints it with the text inside quotes, command substitutions within quotes and heredoc
# bodies removed (the quotes stay), so the guards see only the words the shell runs. Portable awk: no gawk extensions.
BEGIN { RS = "\001" }

# Index of the first character after the line that starts at i.
function next_line(text, i,   eol) {
  eol = index(substr(text, i), "\n")
  return eol ? i + eol : n + 1
}

# i is at "<<". Reads the delimiter into DELIM and returns the index just after it.
function read_delimiter(text, i) {
  i += 2
  if (substr(text, i, 1) == "-") i++
  while (substr(text, i, 1) == " ") i++
  DELIM = ""
  while (i <= n && substr(text, i, 1) ~ /[A-Za-z0-9_'"]/) { DELIM = DELIM substr(text, i, 1); i++ }
  gsub(/['"]/, "", DELIM)
  return i
}

# i is at the start of a heredoc body. Returns the index after the line that holds only the delimiter.
function skip_body(text, i, delimiter,   line) {
  while (i <= n) {
    line = substr(text, i, next_line(text, i) - i)
    sub(/\n$/, "", line)
    gsub(/^[ \t]+|[ \t]+$/, "", line)
    i = next_line(text, i)
    if (line == delimiter) return i
  }
  return n + 1
}

# i is at an opening double quote. Returns the index after the closing one.
function skip_double(text, i,   c) {
  i++
  while (i <= n) {
    c = substr(text, i, 1)
    if (c == "\\") i += 2
    else if (c == "\"") return i + 1
    else if (substr(text, i, 2) == "$(") i = skip_substitution(text, i + 2)
    else i++
  }
  return n + 1
}

# i is just after "$(". Returns the index after the matching ")".
function skip_substitution(text, i,   depth, c, end, rest) {
  depth = 1
  while (i <= n) {
    c = substr(text, i, 1)
    if (c == "\\") i += 2
    else if (c == "'") { end = index(substr(text, i + 1), "'"); i = end ? i + end + 1 : n + 1 }
    else if (c == "\"") i = skip_double(text, i)
    else if (substr(text, i, 2) == "<<" && substr(text, i, 3) != "<<<") {
      i = read_delimiter(text, i)
      if (DELIM != "") {
        rest = substr(text, i, next_line(text, i) - i)
        # The rest of the line (for example `)"`) still counts; the body follows it.
        depth -= gsub(/\)/, ")", rest) - gsub(/\(/, "(", rest)
        if (depth <= 0) return next_line(text, i)
        i = skip_body(text, next_line(text, i), DELIM)
      }
    }
    else if (c == "(") { depth++; i++ }
    else if (c == ")") { depth--; i++; if (depth == 0) return i }
    else i++
  }
  return n + 1
}

{
  text = $0; out = ""; n = length(text); i = 1
  while (i <= n) {
    c = substr(text, i, 1)
    if (c == "\\") { out = out substr(text, i, 2); i += 2 }
    else if (c == "'") { end = index(substr(text, i + 1), "'"); out = out "''"; i = end ? i + end + 1 : n + 1 }
    else if (c == "\"") { out = out "\"\""; i = skip_double(text, i) }
    else if (substr(text, i, 2) == "<<" && substr(text, i, 3) != "<<<") {
      start = i
      i = read_delimiter(text, i)
      out = out "<<" DELIM
      if (DELIM != "") {
        out = out substr(text, i, next_line(text, i) - i)
        i = skip_body(text, next_line(text, i), DELIM)
        if (substr(out, length(out), 1) != "\n") out = out "\n"
      }
    }
    else { out = out c; i++ }
  }
  printf "%s", out
}
