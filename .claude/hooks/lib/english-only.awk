# Prints `file:line: text` for every line with Cyrillic outside the places where Ukrainian is allowed (root CLAUDE.md, Language):
# quoted text in prose and config («...», "...", `...`, and `**...**` in Markdown for a label the reader sees), and string literals in C#, where a comment must be English.
# Input: `git diff -U0` output (only added lines count) or, with -v whole=1 and -v file=..., a plain file. Run with LC_ALL=C.
BEGIN { CYR = "[\320-\323][\200-\277]"; LQ = "\302\253"; RQ = "\302\273" }

# Removes the spans between opening and closing (both strings); an unclosed span runs to the end of the line.
function strip(s, opening, closing,   out, a, b) {
  out = ""
  while ((a = index(s, opening)) > 0) {
    out = out substr(s, 1, a - 1)
    s = substr(s, a + length(opening))
    b = index(s, closing)
    if (b == 0) return out
    s = substr(s, b + length(closing))
  }
  return out s
}

# The comment part of a C# line, with string and char literals removed first.
function cs_comment(s,   i, c, out, q) {
  out = ""; i = 1
  while (i <= length(s)) {
    c = substr(s, i, 1)
    if (c == "\"" || c == "'") {
      q = c; i++
      while (i <= length(s) && substr(s, i, 1) != q) { if (substr(s, i, 1) == "\\") i++; i++ }
      i++; continue
    }
    if (substr(s, i, 2) == "//") return substr(s, i)
    if (substr(s, i, 2) == "/*") return substr(s, i)
    i++
  }
  if (s ~ /^[ \t]*\*/) return s
  return ""
}

function check(path, number, text,   rest) {
  if (path ~ /\.(svg|png|jpg|drawio)$/ || path ~ /(^|\/)CHANGELOG\.md$/) return
  if (path ~ /\.cs$/) rest = cs_comment(text)
  else rest = strip(strip(strip(text, LQ, RQ), "\"", "\""), "`", "`")
  if (path ~ /\.md$/) rest = strip(rest, "**", "**")
  if (rest ~ CYR) print path ":" number ": " text
}

whole { check(file, FNR, $0); next }
/^\+\+\+ / { path = substr($0, 5); sub(/^b\//, "", path); next }
/^@@/ { split($0, h, " "); number = substr(h[3], 2); sub(/,.*/, "", number); number--; next }
/^\+/ { number++; check(path, number, substr($0, 2)) }
