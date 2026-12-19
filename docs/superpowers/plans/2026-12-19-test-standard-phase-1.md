# Test standard, phase 1 (foundation and Digest pilot) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Put the approved test standard in place (xUnit v3, Moq unit tests, Azurite and WireMock integration tests) and migrate the `Digest` feature and `TelegramNotifier` to it.

**Architecture:** Three new test projects next to the old one: `PostAgent.TestKit` (factories and test files shared by both), `PostAgent.UnitTests` (Moq) and `PostAgent.IntegrationTests` (Azurite through Testcontainers or `AZURITE_CONNECTION_STRING`, WireMock.Net). The old `PostAgent.Tests` keeps running on xUnit v3 and loses each class once its new tests cover every behavior.

**Tech Stack:** .NET 10, xunit.v3 4.0.4, xunit.runner.visualstudio 4.0.2, Moq 4.20.72, Testcontainers.Azurite 4.17.0 (image `mcr.microsoft.com/azure-storage/azurite:3.38.0`), WireMock.Net 2.37.0.

**Spec:** `docs/superpowers/specs/2026-12-19-test-standard-design.md`

## Global Constraints

- Naming: class `X` → `XTests`; test `Method_Condition_Result`; `// Arrange`, `// Act`, `// Assert`, one call in Act.
- Handlers: `Verify` with `Times` and exact arguments (including `Times.Never`). Domain-object logic: state before and after with `Assert.Equivalent` on an anonymous object.
- Repeated objects through TestKit factories; repeated mock setups through extension methods in `UnitTests/Mocks/`; JSON data and API responses in files under `TestFiles/` (TestKit, copied to output).
- Integration tests: one emulator per `[CollectionDefinition(Name, DisableParallelization = true)]`, reset in `InitializeAsync`.
- `TestContext.Current.CancellationToken` in new tests; `FakeTimeProvider` for time; `NullLogger<T>.Instance` for loggers.
- Every class `sealed`, `static` or `abstract`; warnings are errors; English identifiers and comments, Ukrainian sample data.
- Never delete an old test class before every behavior it checked is mapped to a new test (list the mapping in the commit body).
- Commit trailers per the `sdlc` skill (`No-changelog:` for test-only commits); the session attribution trailers on every commit.

## Review Focus

1. Azurite rejects the request API version of the current Azure SDKs: start it with `--skipApiVersionCheck` (Testcontainers command and the `npx` line in the docs).
2. Queue messages must be Base64 like production, or a test passes on text the Functions trigger could not read: tests use the production queue options (Task 3).
3. Leftover state between integration tests: `ResetAsync` deletes every container, queue and table; a test that seeds data and one that expects an empty account run in the same collection (Task 3).
4. A WireMock request that matches no mapping returns 404 and looks like a Telegram failure: the stub fails the test on unmatched requests (Task 4).
5. The old project on xUnit v3 must still run all of its tests: the total stays 1251 after Task 1 and only drops by deleted-and-replaced tests later.

---

### Task 1: xUnit v3 for the old project, ADR and package versions

**Files:**
- Modify: `Directory.Packages.props` (replace `xunit` 2.9.3 by `xunit.v3` 4.0.4, `xunit.runner.visualstudio` 4.0.2, add `Moq` 4.20.72, `Testcontainers.Azurite` 4.17.0, `WireMock.Net` 2.37.0)
- Modify: `tests/PostAgent.Tests/PostAgent.Tests.csproj` (`xunit.v3`, `<OutputType>Exe</OutputType>`, `<NoWarn>$(NoWarn);xUnit1051</NoWarn>` with a comment: the old project is retired by phase 3 and keeps `CancellationToken.None`)
- Create: `docs/adr/0031-test-with-moq-and-emulators.md` (`write-adr` skill): Moq for unit tests, Azurite and WireMock for integration tests, replacing hand-written fakes; links the spec.

- [ ] **Step 1:** Make the package and project changes; fix any other v3 break the compiler reports in the old project (no test logic changes).
- [ ] **Step 2:** Run `dotnet build -c Release && dotnet test -c Release`. Expected: `Passed: 1251`, no warnings.
- [ ] **Step 3:** Write the ADR.
- [ ] **Step 4:** Commit "Run the tests on xUnit v3 and record the new test approach".

### Task 2: TestKit and the unit test project

**Files:**
- Create: `tests/PostAgent.TestKit/PostAgent.TestKit.csproj` (class library; references Core, Moq, `Microsoft.Extensions.TimeProvider.Testing`; `TestFiles/**` copied to output)
- Create: `tests/PostAgent.TestKit/TestClock.cs`, `PostFactory.cs`, `PostScoreFactory.cs`, `OptionsFactory.cs`, `ChatResolverFactory.cs`, `EffectiveOptionsFactory.cs`, `TestFiles.cs`, `TestConventions.cs`
- Create: `tests/PostAgent.UnitTests/PostAgent.UnitTests.csproj` (Exe, xunit.v3, runner, Moq, references TestKit, Core, Functions)
- Create: `tests/PostAgent.UnitTests/TestConventionsTests.cs`
- Modify: `SignalFeed.slnx` (add the three projects)

**Interfaces (Produces):**
- `TestClock.Now : DateTimeOffset` = 2026-11-24 08:00 UTC (same as `TestData.Now`); `TestChats.Owner : long` = 42.
- `PostFactory.Scored(string rowKey = "src_1", int score = 5, double hoursAgo = 1, string source = "src") : PostEntity`, `PostFactory.Unscored(string rowKey) : PostEntity`; Topic "Тема", Reason "Причина" as today.
- `OptionsFactory.Default(Action<AgentOptions>? configure = null) : AgentOptions`.
- `ChatResolverFactory.For(params long[] boundChats) : ChatResolver` (real resolver over a `Mock<IChatBindingStore>`).
- `EffectiveOptionsFactory.From(AgentOptions options) : IEffectiveOptions` (a mock returning it).
- `TestFiles.Read(string relativePath) : string` (from `TestFiles/` next to the assembly; throws naming the missing file).
- `TestConventions.ClassesNotSealedStaticOrAbstract(Assembly assembly) : IReadOnlyList<string>`.

- [ ] **Step 1:** Write `TestConventionsTests.Classes_InTestAssemblies_AreSealedStaticOrAbstract` asserting an empty list for the UnitTests and TestKit assemblies; run, expect a compile failure.
- [ ] **Step 2:** Create the projects and `TestConventions` (same rule as `ArchitectureTests.Every_class_is_sealed_static_or_abstract`); run, expect PASS.
- [ ] **Step 3:** Add the factories (only the members listed; later tasks add what they need).
- [ ] **Step 4:** `dotnet build -c Release && dotnet test -c Release`: all projects green.
- [ ] **Step 5:** Commit "Add the unit test project and the shared test kit".

### Task 3: Integration project with Azurite, and DigestRequestQueue

**Files:**
- Create: `tests/PostAgent.IntegrationTests/PostAgent.IntegrationTests.csproj` (Exe, xunit.v3, runner, Testcontainers.Azurite, WireMock.Net, references TestKit, Core)
- Create: `tests/PostAgent.IntegrationTests/Azurite/AzuriteFixture.cs`, `Azurite/AzuriteCollection.cs`
- Create: `tests/PostAgent.IntegrationTests/Digest/Infrastructure/DigestRequestQueueTests.cs`
- Create: `tests/PostAgent.IntegrationTests/TestConventionsTests.cs` (same check, this assembly)
- Modify: `src/PostAgent.Core/Shared/Infrastructure/StorageServices.cs` (expose `public static QueueClientOptions QueueOptions()` returning Base64 options; use it in `AddStorage`)

**Interfaces (Produces):**
- `AzuriteFixture : IAsyncLifetime`: uses `AZURITE_CONNECTION_STRING` when set, else starts `AzuriteBuilder` with image `mcr.microsoft.com/azure-storage/azurite:3.38.0`, in-memory persistence and `--skipApiVersionCheck`.
  Members: `string ConnectionString`, `BlobServiceClient CreateBlobServiceClient()`, `QueueClient CreateQueueClient(string name)` (with `StorageServices.QueueOptions()`), `TableServiceClient CreateTableServiceClient()`, `Task ResetAsync(CancellationToken ct)` (deletes every container, queue and table).
- `AzuriteCollection.Name = "Azurite"`, `[CollectionDefinition(Name, DisableParallelization = true)]`, `ICollectionFixture<AzuriteFixture>`.

- [ ] **Step 1:** Write `DigestRequestQueueTests` (`[Collection(AzuriteCollection.Name)]`, `ResetAsync` in `InitializeAsync`):
  - `EnqueueAsync_WhenQueueDoesNotExist_CreatesQueueAndStoresRequest`: after enqueue, one message whose decoded body gives `DigestRequest.Parse(...) == request`.
  - `EnqueueAsync_Always_SetsThirtyMinuteTimeToLive`: `ExpiresOn - InsertedOn == 30 min`.
  - `EnqueueAsync_Always_WritesBase64Body`: the raw body (client without encoding) is Base64 of `request.ToMessage()`.
- [ ] **Step 2:** Run with `npx azurite --silent --inMemoryPersistence --skipApiVersionCheck &` and `AZURITE_CONNECTION_STRING=UseDevelopmentStorage=true`; expect a compile failure, then implement the fixture, collection and `QueueOptions()`.
- [ ] **Step 3:** Run `dotnet test tests/PostAgent.IntegrationTests -c Release`: PASS. Run the full suite: green.
- [ ] **Step 4:** Commit "Add Azurite integration tests, starting with the digest request queue".

### Task 4: WireMock for the Bot API, and TelegramNotifier

**Files:**
- Create: `tests/PostAgent.IntegrationTests/Telegram/TelegramBotApiStub.cs`, `Telegram/TelegramApiCollection.cs`, `Telegram/RedirectToStubHandler.cs`
- Create: `tests/PostAgent.TestKit/TestFiles/Responses/Telegram/sendMessage.ok.json`, `sendMessage.blocked.json`
- Create: `tests/PostAgent.IntegrationTests/Shared/Notifications/Infrastructure/TelegramNotifierTests.cs`
- Delete: `tests/PostAgent.Tests/Shared/Notifications/TelegramNotifierTests.cs` (after mapping its 6 tests)

**Decision:** no production change. The adapters keep their typed `HttpClient` (each has its own resilience settings, so one shared `ITelegramBotClient` would lose them); the test gives the adapter an `HttpClient` whose `RedirectToStubHandler : DelegatingHandler` rewrites the scheme, host and port of every request to the WireMock server. The spec's "register `ITelegramBotClient` in DI" line is updated to this.

**Interfaces (Produces):**
- `TelegramBotApiStub : IDisposable` (one `WireMockServer`): `HttpClient CreateHttpClient()`, `void Reset()`,
  `StubMethod SendMessage` with `void Responds(string responseFile, HttpStatusCode status = OK)`, `StubMethod ForChat(long chatId)`, `IReadOnlyList<long> ChatIds()`, `IReadOnlyList<string> Bodies()`;
  any request that matches no mapping fails the test with its path.
- `TelegramApiCollection.Name = "TelegramApi"`, same collection shape as Azurite.

- [ ] **Step 1:** List the 6 behaviors of the old `TelegramNotifierTests` and write their new tests, e.g. `SendAsync_WhenOneChatBlockedTheBot_StillDeliversToTheOthers`, `SendAsync_WhenEveryChatFails_Throws`; run, expect a compile failure.
- [ ] **Step 2:** Implement the stub, the handler, the collection and the two JSON files (`{"ok":false,"error_code":403,"description":"Forbidden: bot was blocked by the user"}`). Match `chat_id` by the format Telegram.Bot actually sends (check one recorded body).
- [ ] **Step 3:** Run the integration tests: PASS. Delete the old class; full suite green, old total down by exactly 6.
- [ ] **Step 4:** Commit "Test the Telegram notifier against a WireMock Bot API" with the mapping in the body.

### Task 5: Digest pure logic to the unit project

**Files:**
- Create in `tests/PostAgent.UnitTests/Digest/`: `DigestSelectorTests.cs`, `DigestMessageTests.cs`, `DigestReportTests.cs`, `DigestPeriodTests.cs`, `DigestRequestTests.cs`
- Delete the same five classes in `tests/PostAgent.Tests/Digest/` (13 + 12 + 13 + 9 + 2 = 49 tests)

- [ ] **Step 1:** For each class, list its old behaviors, write the new tests to the standard (static logic: output checks; anything that changes a `PostEntity` or report: state before and after with `Assert.Equivalent`), adding factory members as needed (`DigestReportFactory`, `DigestItemFactory`).
- [ ] **Step 2:** Run the new tests: PASS. Delete the old classes; full suite green.
- [ ] **Step 3:** Commit "Move the digest logic tests to the new standard" with the mapping.

### Task 6: Digest handlers and summarizer to the unit project

**Files:**
- Create: `tests/PostAgent.UnitTests/Digest/DigestJobTests.cs`, `DigestInboxTests.cs`, `OnDemandDigestTests.cs`, `Infrastructure/DigestSummarizerTests.cs`
- Create: `tests/PostAgent.UnitTests/Mocks/PostRepositoryMock.cs`, `NotifierMock.cs`, `DigestSummarizerMock.cs`, `DigestRequestQueueMock.cs`, `ChatClientMock.cs`
- Create: `tests/PostAgent.TestKit/TestFiles/Responses/OpenAI/digest-summary.*.json` (the model answers the old tests held inline)
- Delete the same four classes in `tests/PostAgent.Tests/Digest/` (19 + 6 + 6 + 4 = 35 tests)

**Interfaces (Produces):** `PostRepositoryMock.SetupRecentPosts(this Mock<IPostRepository>, params PostEntity[])`, `VerifyMarkedSent(this Mock<IPostRepository>, params PostEntity[])`; `NotifierMock.SetupSendFailure(this Mock<ITelegramNotifier>, Exception)`; `DigestSummarizerMock.SetupReport(...)`, `SetupFailure(...)`; `ChatClientMock.SetupAnswer(this Mock<IChatClient>, string responseFile)`.

- [ ] **Step 1:** Map the old behaviors; write the new tests. Handlers verify calls with `Times` and exact arguments, including order where the job depends on it (posts marked only after the last message: `MockSequence` or a recorded call list). `DigestSummarizer` mocks `IChatClient` and reads answers from the JSON files; it keeps the real prompts (`DefaultPrompts` moved to TestKit as `PromptsFactory.Default()`).
- [ ] **Step 2:** Run: PASS. Delete the old classes and the fakes no other test uses any more; full suite green.
- [ ] **Step 3:** Commit "Move the digest handler tests to Moq" with the mapping.

### Task 7: Documentation and instructions

**Files:**
- Modify: `docs/developer-guide/code-conventions.md` ("Testing": the standard, replacing the fakes rules for new tests), `code-structure.md` (test projects), `local-development.md` (Docker or `npx azurite ... --skipApiVersionCheck` with `AZURITE_CONNECTION_STRING`), `ci-cd.md` (integration tests need Docker on the runner)
- Create: `.apm/instructions/unit-tests.instructions.md`, `.apm/instructions/integration-tests.instructions.md`; modify `tests.instructions.md` (old project: no new tests here); run `bash .githooks/apm-sync.sh`
- Modify: `AGENTS.md` source (`.apm/instructions/project.instructions.md`) folder list
- Modify: the spec's Telegram line (Task 4 decision)

- [ ] **Step 1:** Grep `docs/`, `.apm/`, `README.md` for `Fakes/`, `PostAgent.Tests`, `TestData`, "mocking librar" and update each hit or leave it consciously.
- [ ] **Step 2:** `dotnet build -c Release`, `dotnet test -c Release`, `dotnet format --verify-no-changes --no-restore`, `apm audit --ci --no-policy` if available: all pass.
- [ ] **Step 3:** `check-before-pr`, then commit "Document the new test standard" and push.
