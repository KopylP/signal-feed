# Test standard, phase 2: migrate every feature, then remove the old project

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every test in `tests/PostAgent.Tests` lives in `tests/PostAgent.UnitTests` or `tests/PostAgent.IntegrationTests` under the standard of ADR-0031, the storage and Telegram adapters have integration tests, and the old project, `Fakes/` and `TestData` are gone.

**Architecture:** The phase 1 pilot (`Digest`) is the template: factories in `tests/PostAgent.TestKit/<Feature>/` (shared ones at the root), mock setups in `tests/PostAgent.UnitTests/Mocks/`, JSON answers in `TestKit/TestFiles/Responses/`, Azurite and WireMock fixtures in the integration project.

**Tech Stack:** xUnit v3 on Microsoft.Testing.Platform, Moq, Testcontainers.Azurite, WireMock.Net.

**Spec:** `docs/superpowers/specs/2026-12-19-test-standard-design.md` (phases 2 and 3).

## Global Constraints

- Names: class `X` → `XTests`; tests `Method_Condition_Result`; `// Arrange`, `// Act`, `// Assert`; Act is one call.
- Handlers by mock verification (exact arguments, `Times`), domain changes by state (`Assert.Equivalent` on an anonymous object).
- `TestClock.Now` / `FakeTimeProvider`, `NullLogger<T>.Instance`, `TestContext.Current.CancellationToken`.
- Every class sealed, static or abstract. English identifiers and comments, Ukrainian test data.
- No production behavior change. Where testability needs a production change, it is the smallest one and is ledgered.
- No coverage lost: every old test maps to a new one (or to a stated reason it is dropped) in the commit body.

## The recipe (every task)

- [ ] Read the old tests of the feature and the code under test.
- [ ] Add the factories and mock extensions the new tests need (reuse before adding).
- [ ] Write the unit tests; run them; read the output.
- [ ] Write integration tests for the feature's `Infrastructure/` adapters that talk to Storage or the Bot API (Azurite or WireMock). Mutate the adapter once to see a test fail, then restore it.
- [ ] Delete the old tests and every fake or `TestData` member nobody uses any more.
- [ ] `dotnet build -c Release`, `dotnet test -c Release`, `dotnet format --verify-no-changes --no-restore`: all pass.
- [ ] Commit "Move the <feature> tests to the new standard" with the old → new mapping, `No-changelog: tests only, no behavior change`; push after `check-before-pr`.

## Tasks

1. **Alerts**: unit tests; integration: `AlertQueue`, `BlobAlertDecisionLock`.
2. **Collecting**: unit tests (`TgMessageMapper` included); integration: `SourceCursors`, `BlobSessionStream`. `TelegramSourceReader` (WTelegramClient, MTProto) has no emulator: unit tests only.
3. **Deduplication**: unit tests; integration: `BlobDeduplicationLock`.
4. **Scoring**: unit tests (`PostScorer` with `ChatClientMock` and JSON answers).
5. **Chat**: unit tests by stage (`Intake`, `Answering`, `Agent`, `Agent/Tools`); integration: `BlobChatStateStore`, `BlobReaderMemoryStore`, `ChatQueue`, `TelegramChatDrafts` and `TelegramChatImages` (WireMock).
6. **Login**: unit tests, the Node.js tests (`LoginSrpTests`, `LoginPageTests`) moved as they are; integration: `BlobLoginAttemptStore`, `BlobSessionStore`, `LoginQueue`.
7. **Pairing, SettingsMenu, Stats, DailySummary, Cleanup, TopicFollowing, Webhook, RunNow**: one commit each.
8. **Shared**: one commit per area (`Posts`, `Settings`, `Notifications`, `Chat`, `Feedback`, `Topics`, `Stats`, `Ai`, `Queues`, `Infrastructure`, the rest); integration for each storage adapter there (`PostRepository`, `PostQueue`, `ChatBindingStore`, `TelegramPanel`, `PoisonQueues`, the blob stores, `BlobLock`, `RenewedBlobLease`, `ConditionalBlobAccess`, `CleanupRequestQueue`, `TopicsToFollowQueue`).
9. **Remove the old project**: `ArchitectureTests` and `CompositionTests` move to the unit project; delete `tests/PostAgent.Tests` (with `Fakes/`, `TestData`, `DefaultPrompts`) from the solution; remove `tests.instructions.md`; update `code-conventions.md`, `code-structure.md`, `project.instructions.md`, `functions.instructions.md`, ADR-0031 (dated update line), `local-development.md` (storage code is now covered).

## Review Focus

1. A migrated test that asserts less than the old one (a weakened check hidden by a new name): the mapping in each commit names both.
2. Integration tests that leave a lease or a blob behind and make a later test pass or fail by order: every test resets the emulator.
3. Conditional writes (ETag) and leases behave in Azurite as in Azure: test the conflict path, not only the happy path.
4. Ukrainian text from the Bot API stub: assert on parsed JSON, never on raw request bodies.
5. `CompositionTests` must still build the app from `ValidSettings` after the move.
