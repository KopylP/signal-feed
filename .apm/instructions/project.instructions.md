---
description: "Project-wide rules: language, documentation, ADRs, skills, releases, commands and C# rules"
applyTo: "**"
---

# Signal Feed

Telegram post-selection agent on Azure Functions (.NET 10, isolated worker): `src/PostAgent.Core` (features, contracts, adapters) and `src/PostAgent.Functions` (the host and the function entry points). Documentation map: `docs/README.md` (User Guide for operators, Developer Guide for architecture, code, CI/CD).
Rules for each part live in the `AGENTS.md` of its folder: `infra/`, `src/PostAgent.Core/`, `src/PostAgent.Functions/`, `src/TgLogin/`, `tools/`, `tests/PostAgent.Tests/`, `prompts/`, `.github/`, `.apm/`.
APM generates them (ADR-0028): edit the instruction in `.apm/instructions/`, never an `AGENTS.md` or `CLAUDE.md` (`.apm/AGENTS.md`).

## Language

- English only for everything we write about the project: instructions, `README.md`, ADRs, skills, Terraform (descriptions and comments), workflows, commit messages, identifiers, logs and error messages.
- Ukrainian only where the end user reads it: the Telegram messages sent by the agent and the text the model returns for them (the prompts in `prompts/` are English and ask for Ukrainian output).
- C# comments are English too. Ukrainian string literals in code and tests (bot messages, test data) stay.

## Keep the docs current

After finishing a task, if anything changed, update the matching guide in `docs/` (`user-guide/` for what an operator sees, `developer-guide/` for how it is built), `README.md` if the entry points changed, and the relevant instruction in `.apm/instructions/` in the same commit
(settings, commands, variables, folder structure, rules we changed). Put a new rule in the instruction of the folder it applies to.
Do not duplicate what the docs already say, and keep every instruction short (about 60 lines at most).

## Record architecture decisions

Record a significant or hard-to-reverse decision (hosting, storage model, identity and access, testing approach, the shape of a pipeline) as an ADR
in `docs/adr/`, using the `write-adr` skill. Never edit an accepted ADR to change its decision: write a new one that supersedes it.
Skip ADRs for small, local or easily reversible choices.

## Skills

Project skills live in `.apm/skills/` (deployed to `.claude/skills/`). **When you develop functionality (a feature, a fix, a setting, a prompt, infrastructure), follow the `sdlc` skill from start to finish.**
It is the roadmap and links the rest: `write-adr`, `write-changelog`, `check-before-pr`, `ship`, `triage-deploy-failure`. Add a skill when a multi-step workflow repeats; keep one-line rules here.

## Releases

A push to `main` that changes code is deployed and released as `vYYYY.MM.DD.<run_number>` (ADR-0005). Write PR titles that read well as release notes (squash merge).
Hooks in `.apm/hooks/` enforce the skills' rules (git, commit messages, PRs, GitHub, Azure, language, packages, tests, docs, changelog, verification, ADRs) and ask before a merge or a deploy; never bypass them.

## Commands

```bash
dotnet restore && dotnet build -c Release --no-restore   # build; warnings are errors
dotnet test -c Release                                    # all tests
dotnet format --verify-no-changes --no-restore            # formatting (.editorconfig); the build job fixes it on a PR and only verifies on main
terraform -chdir=infra fmt -check -recursive && terraform -chdir=infra validate && terraform -chdir=infra/platform validate   # after init -backend=false in both
```

Build and tests must pass before you finish a task.

## General C# rules

- `Nullable` is on and `TreatWarningsAsErrors = true`. Do not silence warnings with `#pragma` or `!`, fix the cause.
- File-scoped namespace matching the folder path (root `PostAgent`). One type per file, and the file name is the type name; the only exception is a private nested record that is just a serialization shape.
- Every class is `sealed` (or `static`) unless it is designed for inheritance. Use primary constructors for DI.
- Code is organized by feature (see `docs/developer-guide/code-structure.md`). Do not put feature logic in `Shared/`, and do not make `Shared/` depend on a feature.
- A method that does I/O is async and takes `CancellationToken ct` as its last parameter and passes it on.
  When catching `Exception`, exclude `OperationCanceledException` (`when (ex is not OperationCanceledException)`).
- Take time from `TimeProvider`, never from `DateTime.Now` or `DateTimeOffset.UtcNow`.
- Logging uses message templates with named parameters (`log.LogInformation("Digest sent: {Count} posts", n)`), no string interpolation.
  Secrets and tokens never reach the logs.
- Names say what a thing does: a class, function, setting, queue or file is named for its work (`DailySummaryFunction`, `PostsCleanup`, `daily-summary`), never for a generic role (`Task`, `Manager`, `Helper`, `Processor`) alone. When behavior changes, rename in the same change (class, function, setting, run-now job, docs); a name that no longer fits is a bug.
- Comments explain why, not what. Do not comment the obvious.
- NuGet versions live only in `Directory.Packages.props`; reference packages in `.csproj` without a version.

## Never commit

Secrets, `local.settings.json`, `terraform.tfvars`, `backend.tf`, state. Do not commit personal data (phone, email, chat id) as default values.
