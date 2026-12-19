# Test with Moq and emulators

- Status: Accepted
- Date: 2026-12-19
- Deciders: Maintainer

## Context

As of 2026-12-19 the suite has 137 test classes (1251 tests, about 15k lines) in one project, `tests/PostAgent.Tests`. Every dependency is replaced by a hand-written fake in `Fakes/` (45 files), and tests are named as sentences.
None of the ~30 Azure adapters in the `Infrastructure/` folders is tested against real storage behavior: the ETag conditions, leases, 404 handling and queue encoding they exist for are only ever replaced by fakes.
The owner wants one standard that reads easily and covers the adapters, before the package upgrades (Application Insights 3, xUnit v3).
The design is in `docs/superpowers/specs/2026-12-19-test-standard-design.md`.

## Decision

We test classes in isolation with Moq in `tests/PostAgent.UnitTests`, and the real adapters against emulators in `tests/PostAgent.IntegrationTests`: Azurite for Blob, Queue and Table storage and WireMock for the Telegram Bot API.
Tests run on xUnit v3 through Microsoft.Testing.Platform (`global.json`), and follow the standard in `docs/developer-guide/code-conventions.md` ("Testing"); the old project is migrated feature by feature after a `Digest` pilot and then removed.

## Options considered

- **Keep hand-written fakes**: no library, fakes are readable; but each new interface needs a new fake class, fakes drift from the real behavior, and the adapters stay untested.
- **Moq for unit tests, emulators for integration tests (chosen)**: call counts and arguments are checked where they matter (handlers), state where the logic changes a domain object, and the adapters meet a real storage API; costs Docker (or a running Azurite) for the integration tests.
- **Mock the Azure SDK clients for "integration" tests**: no Docker, but it checks our idea of Azure rather than Azure, which is exactly what the adapters get wrong.
- **Test against real Azure resources**: the most faithful, but needs credentials and resources in CI and is slow and flaky.

## Consequences

- Integration tests need Docker (GitHub runners have it) or `AZURITE_CONNECTION_STRING` pointing at a running Azurite.
- `dotnet test` uses Microsoft.Testing.Platform; filters use its options, not the VSTest ones.
- Until the migration ends, two styles live side by side; new tests go only to the new projects. `Fakes/`, `TestData` and `PostAgent.Tests` are deleted at the end.
- Services that cannot be emulated (OpenAI, Key Vault) stay mocked in unit tests; an OpenAI WireMock stub can come later.

## Updates

<!-- Append dated notes only (YYYY-MM-DD: note). Never rewrite the sections above after acceptance. -->
2026-12-19: The migration is done: every test of `tests/PostAgent.Tests` moved to `tests/PostAgent.UnitTests` or `tests/PostAgent.IntegrationTests` and the old project, `Fakes/` and `TestData` are deleted. The OpenAI WireMock stub exists (`OpenAIApiStub`, Responses and Chat Completions APIs); only the Telegram user client (MTProto) has no integration test.
