# Local development

**Audience:** developers who want to build, run and test the agent on their own machine, without Azure.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Azure Functions Core Tools v4](https://learn.microsoft.com/azure/azure-functions/functions-run-local)
- [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) (`npm i -g azurite`), a local emulator of Azure Storage
- Terraform (version in `.terraform-version`) only if you touch `infra/`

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
dotnet test -c Release
dotnet format --verify-no-changes --no-restore            # drop --verify-no-changes to fix
terraform -chdir=infra fmt -check -recursive && terraform -chdir=infra validate && terraform -chdir=infra/platform validate   # after init -backend=false in both
python3 -m unittest discover -s .github/scripts                         # the changelog and release script
```

Storage code (`PostRepository`, `BlobLoginAttemptStore`) is not covered by `dotnet test`. Check it by hand against Azurite after changing it.
Locally `SessionKeyId` stays empty, so the session in Azurite is not encrypted (`UnencryptedLocalCipher`); set it to a real key id to test encryption (your `az login` needs the key role).
The tests of the `/login` Mini App run its JavaScript (the SRP proof of the 2FA password) under Node.js, so `node` must be on the PATH.

## Before opening a pull request

The whole path from idea to a change that is ready to deploy is the `sdlc` skill (`.claude/skills/sdlc`). Its last gate is the `check-before-pr` skill. Keep the documentation current in the same commit, add a [`CHANGELOG.md`](../../CHANGELOG.md) entry when behavior, a contract or a setting changes (`write-changelog` skill), and record hard-to-reverse decisions as an [ADR](../adr/README.md).
When you work with Claude Code, the hooks in `.claude/hooks/` hold it to the skills' rules: they block a force push, a release by hand, `terraform apply`, a commit with a broken or missing changelog section, code without a test,
a setting or a function without its docs, personal data, an unformatted staged file, untested code, a push that did not pass `check.sh`, a pull request that breaks the deploy order or leaves out a setup step, a rewritten ADR decision,
a commit message or a title that is not an English imperative, Ukrainian outside quotes, a package version outside `Directory.Packages.props`, a `CLAUDE.md` over 70 lines or an edit before reading its folder's `CLAUDE.md`,
and ask you before a merge, a pull request, a workflow run or a change in Azure. The list is in [`.claude/hooks/CLAUDE.md`](../../.claude/hooks/CLAUDE.md).
What happens after the merge: [CI/CD](ci-cd.md).
