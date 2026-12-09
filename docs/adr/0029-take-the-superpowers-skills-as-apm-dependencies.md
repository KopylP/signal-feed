# Take the superpowers skills as APM dependencies

- Status: Accepted
- Date: 2026-12-09
- Deciders: Maintainer

## Context

The `sdlc` skill links general-purpose skills from [`obra/superpowers`](https://github.com/obra/superpowers) (MIT; v7.0.2 on 2026-12-09)
for clarifying, planning, test-first work and verification. Until now they were "optional helpers, not part of this repository": a session had
them only when its environment had the superpowers plugin, so a cloud session usually did not, and nothing pinned their version.

Since [ADR-0028](0028-manage-the-agent-configuration-with-apm.md) the agent configuration is an APM package that can declare dependencies.
Tried with APM 0.40.0: the whole repository installs as a native Claude plugin (a marketplace in `.claude/settings.json` and a 2.5 MB copy
under `.agents/plugins/`), and selecting its skills from the package is refused because the package also carries hooks for other harnesses.
Each skill folder (`skills/<name>`, with its `SKILL.md`) installs on its own as a virtual package into `.claude/skills/`, without hooks.

## Decision

We declare the superpowers skills the workflow uses in `apm.yml`, one entry per skill folder, pinned to a release tag, and commit what APM
deploys like our own skills. Where a superpowers skill disagrees with this repository (branches, worktrees, finishing a branch, when to ask
the owner), the `sdlc` skill and the folder rules win.

Left out: `using-git-worktrees` and `finishing-a-development-branch` (the session gives the branch; merging and deploying are the owner's,
through `ship`), `using-superpowers` and `diagnosing-superpowers` (they serve the plugin, which is not installed).

## Options considered

- **Keep them optional**: nothing to maintain; most sessions run without them, and `sdlc` points to skills that are not there.
- **The whole repository as a Claude plugin**: every skill and its session hook, updated together; adds a marketplace and a plugin copy to the
  repository, brings `using-git-worktrees` and `finishing-a-development-branch`, which contradict our rules, and a session-start hook we do not review.
- **Copy the skills into `.apm/skills/`**: full control; no upstream updates, and the copy drifts unnoticed.
- **One APM dependency per skill, pinned** (chosen): only the skills we use, reviewed and updated by changing the tag; eleven entries in `apm.yml`
  instead of one, and the skills lose their `superpowers:` prefix.

## Consequences

- Every session has the skills, including cloud sessions, with no plugin setup.
- Updating is a change of `ref` in `apm.yml` and a sync; read the upstream changes before you bump it, as for any dependency.
- Some superpowers skills still mention `superpowers:<name>` or a skill we left out; read the prefix as the installed skill of that name,
  and take a left-out step from `sdlc` instead.
- Revisit if APM can select skills from a package that carries hooks, or if the skills start to contradict the workflow more than they help.

## Updates

<!-- Append dated notes only (YYYY-MM-DD: note). Never rewrite the sections above after acceptance. -->
