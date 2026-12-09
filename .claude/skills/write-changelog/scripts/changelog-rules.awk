# The rules of the write-changelog skill, checked over CHANGELOG.md. Called by validate.sh, which passes:
#   old    space-separated section names that already exist on main (their content is history and gets the structural checks only)
#   have_base  1 when `old` comes from main; without it, released sections count as history
#   tags   space-separated words already used by release tags
#   today  today's UTC date, YYYY-MM-DD
# Prints one line per broken rule. Portable awk: no gawk extensions, no regex intervals.

BEGIN {
  split("Setup required|Contract changes|Added|Logic|Improved|Fixed|Security|Removed / Deprecated|Dependencies", ORDER, "|")
  for (k = 1; k <= 9; k++) RANK[ORDER[k]] = k
  FIELDS["Setup required"] = "Where Value Apply"
  FIELDS["Contract changes"] = "Before After Affects Migration"
  FIELDS["Added"] = "Enable Settings Limits"
  FIELDS["Logic"] = "Before After Effect"
  split(old, list, " "); for (k in list) OLD[list[k]] = 1
  split(tags, list, " "); for (k in list) TAG[list[k]] = 1
  section = ""; new_sections = 0; seen_released = 0
}

function fail(message) { print "changelog: " (section != "" ? section ": " : "") message; failed = 1 }

function is_word(s) { return s ~ /^[a-z][a-z][a-z]+$/ && length(s) <= 20 }
function is_date(s) { return s ~ /^[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]$/ }

function close_entry(   count, names, k, value) {
  if (entry == "") return
  if (is_new && category in FIELDS) {
    count = split(FIELDS[category], names, " ")
    for (k = 1; k <= count; k++)
      if (!(names[k] in FIELD)) fail(category ": entry " entry " has no `" names[k] ":` line (write `none` if it does not apply)")
    if (category == "Contract changes" && breaking) {
      value = tolower(FIELD["Migration"]); gsub(/[ .`]/, "", value)
      if (value == "" || value == "none") fail("Contract changes: breaking entry " entry " needs a migration, not `none`")
    }
  }
  entry = ""; breaking = 0
  for (k in FIELD) delete FIELD[k]
}

function close_category() {
  close_entry()
  if (is_new && category != "" && entries == 0) fail("category " category " is empty: leave empty categories out")
  category = ""; entries = 0
}

function close_section() {
  close_category()
  if (section != "" && categories == 0) fail("the section has no category")
  section = ""; categories = 0; is_new = 0; last_rank = 0
  for (k in USED) delete USED[k]
}

# Bans what the skill calls out: code-rearranging words and commit hashes.
function check_wording(line,   lower, count, tokens, k, t) {
  lower = tolower(line)
  if (lower ~ /(^|[^a-z])(refactor|refactored|refactoring|cleaned up|clean up|various fixes)([^a-z]|$)/)
    fail("say what changed for the operator, not \"refactored\", \"cleaned up\" or \"various fixes\": " line)
  count = split(lower, tokens, /[^0-9a-z]+/)
  for (k = 1; k <= count; k++) {
    t = tokens[k]
    if (length(t) >= 7 && length(t) <= 40 && t ~ /^[0-9a-f]+$/ && t ~ /[0-9]/ && t ~ /[a-f]/)
      fail("no commit hashes in entries (" t "); a pull request number `(#12)` is welcome")
  }
}

/^## / {
  close_section()
  heading = $0
  sub(/[ \t]+$/, "", heading)
  name = heading; sub(/^## \[/, "", name); sub(/\].*$/, "", name)
  date = heading; sub(/^## \[[^]]*\] - /, "", date)
  released = name ~ /^v[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+(-[a-z]+)?$/
  pending = is_word(name)
  section = name
  if (heading != "## [" name "] - " date || !is_date(date) || !(pending || released)) {
    fail("bad heading `" heading "`: a pull request writes `## [word] - YYYY-MM-DD`, the pipeline writes `## [vYYYY.MM.DD.N-word] - YYYY-MM-DD`")
    next
  }
  if (name in SEEN) fail("duplicate section")
  SEEN[name] = 1
  is_new = !(name in OLD)
  if (released) {
    seen_released = 1
    if (!have_base) is_new = 0
    if (is_new) fail("a released heading is written only by the pipeline: name the section with a word from new-word.sh")
    next
  }
  if (seen_released) fail("a pending section must be above every released one: add new sections at the top")
  if (is_new) {
    new_sections++
    if (name in TAG) fail("the word is already used by a release tag: take another from new-word.sh")
    if (date > today) fail("the date " date " is in the future: use today's UTC date")
  }
  next
}

section == "" { next }

/^### / {
  close_category()
  category = substr($0, 5); sub(/[ \t]+$/, "", category)
  categories++
  if (!(category in RANK)) { fail("unknown category `" category "`"); next }
  if (category in USED) fail("category " category " appears twice")
  else if (RANK[category] < last_rank) fail("category " category " is out of order (" ORDER[1] " → ... → " ORDER[9] ")")
  USED[category] = 1
  last_rank = RANK[category]
  next
}

/^- / {
  if (category == "") { if (is_new) fail("an entry outside a category: " $0); next }
  close_entry()
  entries++
  entry = $0
  if (!is_new) next
  check_wording($0)
  if (!(category in FIELDS)) next
  if ($0 !~ /^- \*\*[^*]+\*\*/) fail(category ": an entry starts with its name in bold, `- **<name>**`: " $0)
  else { entry = $0; sub(/^- /, "", entry); sub(/\*\*[^*]*$/, "**", entry) }
  if (category == "Setup required" && $0 !~ /\*\*: (required|optional)/)
    fail("Setup required: say whether " entry " is `required` or `optional` right after the name")
  if (category == "Contract changes") {
    if ($0 ~ /\(breaking\)/) breaking = 1
    else if ($0 !~ /\(compatible\)/) fail("Contract changes: mark " entry " `(breaking)` or `(compatible)`")
  }
  next
}

/^[ \t]+- / {
  if (!is_new || entry == "") next
  check_wording($0)
  if (!(category in FIELDS)) { fail(category ": short categories are one line per entry, no sub-items: " $0); next }
  line = $0; sub(/^[ \t]+- /, "", line)
  if (line ~ /^[A-Za-z]+:/) {
    key = line; sub(/:.*$/, "", key)
    value = line; sub(/^[A-Za-z]+:[ \t]*/, "", value)
    FIELD[key] = value
  }
  next
}

END {
  close_section()
  if (new_sections > 1) { section = ""; fail("a pull request adds one section, this branch adds " new_sections) }
  for (name in OLD) if (!(name in SEEN)) { section = ""; fail("the section " name " from main is gone or renamed: never rewrite sections that are on main") }
  exit failed
}
