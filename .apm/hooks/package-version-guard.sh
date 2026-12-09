#!/usr/bin/env bash
# PreToolUse (Bash): NuGet versions live only in Directory.Packages.props (root AGENTS.md, General C# rules; tools/AGENTS.md).
# A staged `Version=` or `VersionOverride=` on a PackageReference, or `#:package Name@version` in a file-based app, is blocked.
set -u
. "$(dirname -- "$0")/lib/hook.sh"

command="$(hook_field tool_input.command)"
dir="$(commit_dir "$command")"
[ -n "$dir" ] || exit 0
cd "$dir" && cd "$(git rev-parse --show-toplevel 2>/dev/null)" || exit 0

found="$(git diff --cached -U0 -- '*.csproj' '*.props' '*.targets' '*.cs' ':(exclude)Directory.Packages.props' | awk '
  /^\+\+\+ / { path = substr($0, 7); next }
  /^\+/ && path !~ /\.cs$/ && /<PackageReference[^>]*(Version|VersionOverride)=/ { print "- " path ": " substr($0, 2) }
  /^\+#:package[ \t]+[^ \t]+@/ && path ~ /\.cs$/ { print "- " path ": " substr($0, 2) }')"
[ -n "$found" ] || exit 0
deny "Blocked: a package version outside Directory.Packages.props (root AGENTS.md: \"NuGet versions live only in Directory.Packages.props\"):" "$found" \
  "Reference the package without a version (\`<PackageReference Include=\"Name\" />\`, \`#:package Name\`) and set it in Directory.Packages.props."
