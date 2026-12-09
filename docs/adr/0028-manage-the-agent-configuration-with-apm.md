# Manage the agent configuration with APM

- Status: Accepted
- Date: 2026-12-09
- Deciders: Maintainer

## Context

Claude Code reads the project's skills from `.claude/skills/`, its guard hooks from `.claude/hooks/` (registered in `.claude/settings.json`)
and the rules of each folder from a hand-written `CLAUDE.md` next to the code. Every file was edited where the harness reads it, so nothing
recorded which version of the configuration a clone had, nothing checked that the parts still fit together, and the rules were tied to one
harness. External skills (the `superpowers:*` helpers the `sdlc` skill mentions) could only be copied by hand.

[APM](https://github.com/microsoft/apm) (Agent Package Manager, Microsoft, open source; 0.40.0 on 2026-12-09) treats this configuration as
dependencies: `apm.yml` declares the package and what it depends on, the sources live in `.apm/`, `apm install` writes them in each
harness's format and records a hash of every file it wrote in `apm.lock.yaml`, `apm compile` turns instructions into `AGENTS.md` files, and
`apm audit --ci` reports any difference between the sources, the lockfile and the files on disk.

A clone must work without APM: a Claude Code cloud session clones the repository and starts Claude before anything could run `apm install`,
and Claude reads the skills, hooks and rules at the start of a session.

## Decision

We keep the skills (`.apm/skills/`), the guard hooks (`.apm/hooks/`, registered in `.apm/hooks/guards.json`) and the folder rules
(`.apm/instructions/<name>.instructions.md`, one per folder, scoped with `applyTo`) as APM sources, and generate from them, for the `claude`
target, `.claude/skills/`, `.claude/hooks/signal-feed/`, the hooks in `.claude/settings.json`, and an `AGENTS.md` in each folder with a
`CLAUDE.md` that imports it. The generated files and `apm.lock.yaml` are committed. Git hooks in `.githooks/` regenerate them
(`pre-commit` regenerates and stages, `post-merge` and `post-checkout` regenerate after the sources changed), and the `agent-config`
workflow fails a pull request whose generated files do not match their sources.

## Options considered

- **Keep editing `.claude/` and `CLAUDE.md` by hand**: nothing new to learn; no lockfile, no drift check, no way to depend on shared skills, Claude Code only.
- **APM, generated files ignored by git (like `node_modules`)**: one copy of each file in the repository; but a fresh clone and a cloud session
  would start with no skills, hooks or rules until someone runs `apm install`, and a cloud environment would need a setup script for it. Rejected.
- **APM, generated files committed and kept in step by git hooks and CI** (chosen): works in any clone, as APM recommends; the price is two
  copies of each file in the repository and a sync step after each change.

## Consequences

- Rules, skills and hooks are edited only in `.apm/` and `apm.yml`. `generated-files-guard.sh` blocks an edit of a generated file, and
  `apm-sync-guard.sh` blocks a commit whose generated files do not match (it gives way to the `pre-commit` hook when `.githooks` is enabled).
- Each clone enables the git hooks once (`git config core.hooksPath .githooks`) and installs the APM version that `apm.lock.yaml` names; another
  version can render the files differently. Without APM, `bash .githooks/apm-sync.sh` says what to install.
- `apm compile` runs before `apm install` (`.githooks/apm-sync.sh`): install keeps an instruction in `.claude/rules/` until a compiled `AGENTS.md`
  carries it. The very first migration needed one `apm compile --force-instructions` to get past that.
- A hook runs from `.claude/hooks/signal-feed/`, so it finds the project through `$CLAUDE_PROJECT_DIR` or git, not by a path relative to itself.
- The agent configuration does not deploy: `deploy.yml` ignores it, and `agent-config.yml` runs the drift check and the hook tests instead.
- External skills and MCP servers can now be added as dependencies in `apm.yml` and are pinned in the lockfile. Other targets (Copilot, Codex,
  Cursor) can be added to `targets:` later; each brings its own generated folder.
- Revisit when APM reaches 1.0 (the CLI is pre-1.0 and its output format still changes between versions) or if keeping the copies in step costs more than it saves.

## Updates

<!-- Append dated notes only (YYYY-MM-DD: note). Never rewrite the sections above after acceptance. -->

- 2026-12-09: The first external dependency, the `obra/superpowers` skills, is recorded in [ADR-0029](0029-take-the-superpowers-skills-as-apm-dependencies.md).
