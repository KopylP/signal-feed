# Fingerprints of what was verified, shared by verification-recorder.sh, verification-guard.sh and verification-stop.sh.
# A fingerprint is a git tree hash of the working tree (tracked and untracked files, not ignored ones), so it says
# exactly which code the tests or the pre-PR check ran on. Source after lib/hook.sh, from inside the repository.

# What the build and the tests read: a change here needs a new test run.
CODE_PATHS="src tests prompts Directory.Build.props Directory.Packages.props SignalFeed.slnx .editorconfig"

verification_dir() {
  dir="$(git rev-parse --git-common-dir 2>/dev/null)/claude-sdlc"
  mkdir -p "$dir" && printf '%s\n' "$dir"
}

# Tree hash of the whole working tree, without touching the real index.
worktree_tree() {
  index="$(mktemp)"
  cp "$(git rev-parse --git-dir)/index" "$index" 2>/dev/null || rm -f "$index"
  GIT_INDEX_FILE="$index" git add -A >/dev/null 2>&1
  GIT_INDEX_FILE="$index" git write-tree
  rm -f "$index"
}

# Hash of the code paths of a tree (`worktree_tree`, `HEAD^{tree}`, `origin/main^{tree}`).
code_of() {
  # shellcheck disable=SC2086 # CODE_PATHS is a list of plain paths
  git ls-tree "$1" -- $CODE_PATHS | git hash-object --stdin
}

recorded() {
  cat "$(verification_dir)/$1" 2>/dev/null
}

record() {
  printf '%s\n' "$2" > "$(verification_dir)/$1"
}
