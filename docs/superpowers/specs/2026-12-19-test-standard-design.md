# Test standard: Moq for unit tests, emulators for integration tests

Date: 2026-12-19. Status: approved by the owner in conversation; this document records it.

## Intent

The owner wants tests that read easily and follow one standard, written before the package upgrades (all packages, Application
Insights 3, xUnit v3). Today the suite has 137 test classes (~15k lines) built on hand-written fakes, and none of the ~30 Azure
adapters in `Infrastructure/` folders is tested against real storage behavior (ETag conditions, leases, 404 handling, serialization):
fakes stand in for them everywhere.

## Goals

- One written standard for unit and integration tests, applied to every test in the end.
- Unit tests isolate the class under test with Moq.
- Integration tests run the real adapters against emulators: Azurite for Blob, Queue and Table storage, WireMock for the Telegram Bot API.
- No loss of coverage during the migration.

## Non-goals

- Integration tests against real Azure resources.
- Emulating OpenAI or Key Vault in the pilot (see "Left to the builder").
- Upgrading the non-test packages; that comes after the migration, as its own step.

## Anti-goals

- Tests that are shorter but say less: anonymous random data (AutoFixture) that hides what a test is about.
- "Integration" tests that only mock the Azure SDK.
- Two standards living side by side for good.

## The standard (decided by the owner)

1. **Projects.** `tests/PostAgent.UnitTests` (Moq, no Docker, fast) and `tests/PostAgent.IntegrationTests` (Azurite, WireMock).
   Folders mirror `src/PostAgent.Core` features; function classes are tested in their feature folder.
2. **Names.** Class `X` is tested by `XTests`. A test is named `Method_Condition_Result`
   (`RunAsync_WhenTelegramSendFails_NeverMarksPostsSent`).
3. **Layout.** `// Arrange`, `// Act`, `// Assert` comments; Act is a single call. `[Theory]` for a set of inputs.
4. **Handlers** (classes that coordinate dependencies: jobs, inboxes, processors) are tested by verifying the mocks:
   how many times and with which arguments (`Verify(..., Times.Once)` with exact arguments), including `Times.Never` for what must not happen.
5. **Concrete logic that changes a domain object** that cannot be mocked (`PostEntity`, settings records) is tested by state:
   the state before (asserted in Arrange) and the expected state after, with `Assert.Equivalent` on an anonymous object
   that lists only the properties the behavior is about.
6. **Repeated objects** come from test factories (`PostFactory`, `PostScoreFactory`, `OptionsFactory`, `ChatResolverFactory`, ...):
   static methods with named parameters and readable Ukrainian sample data. Repeated mock setups and verifications are extension
   methods in `Mocks/` (`SetupRecentPosts`, `SetupSendFailure`, `VerifyMarkedSent`).
7. **Test data and API responses** live in JSON files (`TestFiles/`, `Responses/Telegram/*.json`), read by one helper.
8. **Fixtures** are xUnit fixtures (not AutoFixture). Integration tests share one emulator per collection:
   `[CollectionDefinition(Name, DisableParallelization = true)]` with an `ICollectionFixture`, and every test resets the emulator
   in `InitializeAsync`, so tests neither run in parallel against it nor see each other's data.
9. **Time** comes from `FakeTimeProvider` (Microsoft's test clock, kept).
10. **xUnit v3**: `IAsyncLifetime` with `ValueTask`, `TestContext.Current.CancellationToken` in place of `CancellationToken.None`.

Kept as they are, in the unit project: `ArchitectureTests`, `CompositionTests` (with `ValidSettings`), the Node.js tests
(`LoginSrpTests`, `LoginPageTests`), and the model contract tests (`ChatModelRequestTests`, `ChatStreamingRequestTests`,
`PromptLibraryTests`, `ModelSchemaTests`), renamed only where the name rule asks.

## Approaches considered

- **A. Everything at once:** rewrite all 137 classes and add all adapter tests in one change. One standard at the end, but too large
  to review and easy to lose coverage in.
- **B. Foundation only, the rest when touched:** cheap now, but fakes and Moq would live side by side indefinitely.
- **C. Phased with a pilot (chosen by the owner):** foundation plus one feature fully migrated, then one feature per step, then cleanup
  and the package upgrades. The standard is tried on real code while changing it is still cheap; each step stays reviewable.

## Phases

1. **Foundation and pilot (`Digest`).**
   - xUnit v3 in all test projects (old one included, so the whole suite runs on one version).
   - Create both new projects, add Moq, Testcontainers.Azurite and WireMock.Net to `Directory.Packages.props`.
   - Shared infrastructure: factories, `Mocks/` extensions, JSON file helper, `AzuriteFixture` + `AzuriteCollection`,
     `TelegramBotApiStub` + `TelegramApiCollection`.
   - Telegram adapters build `TelegramBotClient` with the fixed `api.telegram.org` address over their own typed `HttpClient`
     (each with its own resilience). Decided during the build (2026-12-19): no production change and no shared `ITelegramBotClient`
     in DI; the test gives the adapter an `HttpClient` whose handler (`RedirectToStubHandler`) sends every request to WireMock.
   - Migrate `Digest` unit tests; add integration tests for `DigestRequestQueue` (Azurite) and `TelegramNotifier` (WireMock).
     Delete the old `Digest` tests only once the new ones cover each behavior.
   - ADR (testing approach: Moq and emulators instead of hand-written fakes), `code-conventions.md` "Testing",
     the tests instruction in `.apm/instructions/`, `ci-cd.md` / `local-development.md` (Docker for integration tests).
2. **One feature per step:** Alerts, Collecting, Deduplication, Scoring, Chat, Login, Pairing, SettingsMenu, Stats, DailySummary,
   Cleanup, TopicFollowing, Webhook, RunNow, then `Shared/`. Each step: unit tests to the standard plus integration tests for that
   feature's adapters.
3. **Cleanup:** delete `Fakes/`, `TestData` and the old `PostAgent.Tests` project.
4. **Package upgrades:** all packages, Application Insights 3 (including the `Microsoft.Extensions.Caching.Memory 1.0.0` it stops pulling).

## Constraints

- Build treats warnings as errors; every test class is `sealed` (`ArchitectureTests`).
- CI runs `dotnet test` on `ubuntu-latest`, which has Docker, so Testcontainers works there.
- This cloud session has no Docker but has Node.js (see below).

## Calls made by the builder (owner may correct)

- **Azurite without Docker:** `AzuriteFixture` uses the connection string in `AZURITE_CONNECTION_STRING` when it is set (an Azurite
  already running, e.g. `npx azurite`), and otherwise starts a Testcontainers container. CI and a developer with Docker need nothing;
  a machine without Docker (this session) can still run the integration tests.
- **Coverage check per step:** before deleting an old test class, every behavior it checked is listed against a new test
  (or deliberately dropped as pinning a constant or testing a fake, which the conventions already forbid).
- **Moq version:** the latest 4.20.x (4.20.2 and later have no SponsorLink).
- **Today's aspect files** (`SettingsEditorSafetyTests`, `ChatToolsTests` covering several tools, ...) become one `XTests` per class;
  a class too large for one file is split as `partial class XTests` over `XTests.<Method>.cs` files.
- **Sealed collaborators** that Moq cannot mock (`ChatResolver`) are built for real by a factory over mocked interfaces.

## Left to the builder

- OpenAI calls (`DigestSummarizer`, chat): stay as today's request tests over a handler; a WireMock version can come in a later step.
- Key Vault (`ISessionCipher` key wrap): mocked in unit tests; no emulator exists.
- Exact factory method names and which mock extensions exist: grow them from the tests that need them, no speculative helpers.
