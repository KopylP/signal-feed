# Local development

**Audience:** developers who want to build, run and test the agent on their own machine, without Azure.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Azure Functions Core Tools v4](https://learn.microsoft.com/azure/azure-functions/functions-run-local)
- [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) (`npm i -g azurite`), a local emulator of Azure Storage
- Docker for the integration tests (or a running Azurite, see below)
- Terraform (version in `.terraform-version`) only if you touch `infra/`
- [APM](https://github.com/microsoft/apm) (the version in `apm.lock.yaml`: `pip install apm-cli==<version>`) only if you change skills, hooks or folder rules

You still need real credentials for Telegram and OpenAI: see the [overview](../user-guide/overview.md#what-you-need).

## Run the agent

```bash
azurite --silent --location .azurite &
cp src/PostAgent.Functions/local.settings.json.example src/PostAgent.Functions/local.settings.json
# fill in the placeholders: OpenAI key, bot token, Telegram data
# The webhook needs a public URL, so locally add "TelegramChatId": "<your chat id>" instead of pairing (pairing is then off).

# one-off Telegram sign-in (the session goes to Azurite)
export TELEGRAM_API_ID=... TELEGRAM_API_HASH=... TELEGRAM_PHONE=+380...
dotnet run --project src/TgLogin -- "UseDevelopmentStorage=true"

cd src/PostAgent.Functions && func start
```

Locally the tables, queue and container are created automatically. To see a result right away, trigger a timer by hand:

```bash
curl -X POST http://localhost:7071/admin/functions/CollectorFunction -H "Content-Type: application/json" -d "{}"
```

Or start a job through the queue, the same way as in Azure (`ManualRunsEnabled` is `true` in the example settings):

```bash
dotnet run tools/run-now.cs -- collect        # collect | digest | alert | daily-summary; storage defaults to Azurite
```

If Azurite answers `The API version ... is not supported`, start it with `--skipApiVersionCheck` or update it. Against Azure see [run a job now](../user-guide/configuration.md#run-a-job-now).

`local.settings.json` is in `.gitignore`. Never commit it, and never put real values in the `.example` file.

## Build, test, format

Run these before you push. They are the same checks the pipeline runs, and warnings are errors.

```bash
dotnet restore && dotnet build -c Release --no-restore
dotnet test -c Release                                    # all projects; one: dotnet test --project tests/PostAgent.UnitTests
dotnet format --verify-no-changes --no-restore            # drop --verify-no-changes to fix
terraform -chdir=infra fmt -check -recursive && terraform -chdir=infra validate && terraform -chdir=infra/platform validate   # after init -backend=false in both
python3 -m unittest discover -s .github/scripts                         # the changelog and release script
```

`tests/PostAgent.IntegrationTests` runs the adapters against Azurite and WireMock stubs of the Bot API and OpenAI. It starts Azurite in Docker
(Testcontainers) by itself. Without Docker, start Azurite and point the tests at it; they delete every container, queue and table in it,
so they refuse a connection string whose endpoints are not on this machine:

```bash
npx azurite --silent --inMemoryPersistence --skipApiVersionCheck --disableTelemetry &
AZURITE_CONNECTION_STRING=UseDevelopmentStorage=true dotnet test -c Release
```

The Telegram user client (`TelegramSourceReader`, `WTelegramUserLogin`, MTProto) has no emulator: check a change to it by hand against Telegram.
Locally `SessionKeyId` stays empty, so the session in Azurite is not encrypted (`UnencryptedLocalCipher`); set it to a real key id to test encryption (your `az login` needs the key role).
The tests of the `/login` Mini App run its JavaScript (the SRP proof of the 2FA password) under Node.js, so `node` must be on the PATH.

## Agent configuration (APM)

The skills, the guard hooks and the rules of each folder are an [APM](https://github.com/microsoft/apm) package ([ADR-0028](../adr/0028-manage-the-agent-configuration-with-apm.md)).
Their sources live in `.apm/` (`skills/`, `hooks/`, `instructions/`) and `apm.yml`; APM generates what Claude Code reads (`.claude/skills/`, `.claude/hooks/`,
the hooks in `.claude/settings.json`, an `AGENTS.md` with a `CLAUDE.md` in each folder with rules) and `apm.lock.yaml`. The generated files are committed, so a clone works without APM.

```bash
git config core.hooksPath .githooks   # once per clone: pre-commit regenerates and stages, post-merge and post-checkout regenerate
bash .githooks/apm-sync.sh            # by hand: apm compile, then apm install
apm audit --ci --no-policy            # the generated files match the sources (the agent-config workflow runs it too)
bash .apm/tests/guards.test.sh        # the hook tests
```

Edit only the sources: a hand edit of a generated file is overwritten by the next sync, and Claude Code is blocked from making one.
The skills from [`obra/superpowers`](https://github.com/obra/superpowers) that the `sdlc` skill links (`brainstorming`, `writing-plans`, `test-driven-development` and others) are dependencies in `apm.yml`, pinned to a tag ([ADR-0029](../adr/0029-take-the-superpowers-skills-as-apm-dependencies.md)); to update them, change the `ref` and run the sync.

## Before opening a pull request

Write code by the [code conventions](code-conventions.md). The whole path from idea to a change that is ready to deploy is the `sdlc` skill (`.apm/skills/sdlc`); it ends each change with the [Improve phase](self-improvement.md), which turns what the change taught into a guard, a test, a convention or a lesson. Its last gate is the `check-before-pr` skill. Keep the documentation current in the same commit, add a [`CHANGELOG.md`](../../CHANGELOG.md) entry when behavior, a contract or a setting changes (`write-changelog` skill), and record hard-to-reverse decisions as an [ADR](../adr/README.md).
When you work with Claude Code, the hooks in `.apm/hooks/` hold it to the skills' rules: they block a force push, a release by hand, `terraform apply`, a commit with a broken or missing changelog section, code without a test,
a setting or a function without its docs, personal data, an unformatted staged file, untested code, a push that did not pass `check.sh`, a pull request that breaks the deploy order or leaves out a setup step, a rewritten ADR decision,
a commit message or a title that is not an English imperative, Ukrainian outside quotes, a package version outside `Directory.Packages.props`, an instruction over 70 lines, an edit before reading its folder's `AGENTS.md` (and a `.cs` edit before reading the code conventions), an edit of a file APM generates or a commit of generated files that do not match their sources,
and ask you before a merge, a pull request, a workflow run or a change in Azure. The list is in [`.apm/instructions/agent-config.instructions.md`](../../.apm/instructions/agent-config.instructions.md).
What happens after the merge: [CI/CD](ci-cd.md).
