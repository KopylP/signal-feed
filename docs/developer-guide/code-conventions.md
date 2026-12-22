# Code conventions

**Audience:** every developer and coding agent; mandatory reading before writing or reviewing code. Folder-specific rules stay in each folder's `AGENTS.md` (generated from `.apm/instructions/`).

Sources in parentheses: a project rule (this file is where it lives), an ADR, an `AGENTS.md` (written in `.apm/instructions/`), a pull request or commit, or a path where the convention is seen in the code.

## Language and style

- Write everything about the project in English: identifiers, comments, logs, error messages, docs, commit messages (project rule).
- Write Ukrainian only where the end user reads it: Telegram messages and the text the model returns for them; Ukrainian string literals in code and tests stay (project rule, commit 9bf80bc).
- Follow `.editorconfig`; `dotnet format` fixes it and the build job verifies it (`.editorconfig`, ADR-0006).
- Use a file-scoped namespace that matches the folder path, root `PostAgent` (project rule).
- Put `using` directives outside the namespace, `System` first, in one group (`.editorconfig`).
- Always use braces, even for one statement; Allman style, opening brace on a new line (`.editorconfig`).
- Use language keywords (`string`, `int`), never `this.`, and always write the accessibility modifier (`.editorconfig`).
- Prefer `var`, collection expressions (`[]`), pattern matching and expression bodies for one-line members (`.editorconfig`).
- Format and parse invariant data with `CultureInfo.InvariantCulture` and compare strings with an explicit `StringComparison.Ordinal`/`OrdinalIgnoreCase` (seen in `src/PostAgent.Core/DailySummary/DailySummaryJob.cs`).

## Project and folder structure

- Keep the agent in `PostAgent.Core` (no Azure Functions package) and only `Program`, `host.json` and `[Function]` classes in `PostAgent.Functions` (ADR-0020).
- Organize by feature: a feature is a folder with its logic, interfaces, models and `XxxServices.AddXxx` at the root (`src/PostAgent.Core/AGENTS.md`).
- Put a feature's adapters (Azure, Telegram, the model) in its `Infrastructure/` subfolder; keep the interface they implement at the feature root (seen in `src/PostAgent.Core/Scoring/IPostScorer.cs` and `Scoring/Infrastructure/PostScorer.cs`).
- Use the Azure and OpenAI SDKs only in an `Infrastructure/` folder: no `using Azure...` or `using OpenAI...` in logic, models or `XxxServices` (`ArchitectureTests`). A version passes through the logic as a `string ETag`.
- Split a large feature by stage (`Chat/Intake`, `Answering`, `Agent`); a stage never reaches into another's internals (`src/PostAgent.Core/AGENTS.md`, PR #21).
- Never let features reference each other; share types through `Shared/`, and never let `Shared/` reference a feature or hold feature logic (project rule, `ArchitectureTests`).
- Move code that two features copy into one `Shared/` type instead of keeping copies (PR #49: `BotCommandText`, `ChatResolver.ServesAsync`, `ConditionalBlobAccess`).
- Give each class one responsibility; split a class that does several jobs into named types (PR #49: `SettingsEditor` into `OverridesChanges`, `SettingsProposals`, `MenuState`).
- Register a new feature in `ServiceCollectionExtensions.AddPostAgent` and put its thin function in the same folder name in `PostAgent.Functions` (`docs/developer-guide/code-structure.md`).
- Keep namespaces unchanged when files move between projects; move them with `git mv` (ADR-0020, PR #43).

## Naming

- Name a class, function, setting, queue or file for its work (`DailySummaryFunction`, `PostsCleanup`, `daily-summary`), never for a generic role (`Task`, `Manager`, `Helper`, `Processor`) alone (project rule).
- When behavior changes, rename in the same change (class, function, setting, run-now job, docs); a name that no longer fits is a bug (project rule, ADR-0024: `EmbeddingFunction` became `DeduplicationFunction`).
- One type per file, and the file name is the type name; the only exception is a private nested record that is just a serialization shape (project rule, seen in `Shared/Chat/ChatStateJson.cs`).
- Interfaces start with `I`; types, constants and static fields are PascalCase; private fields are `_camelCase` (`.editorconfig`).
- Name a webhook command handler `XxxInbox` (`StatsInbox`, `PairingInbox`), a timer job `XxxJob`, a queue message `XxxRequest`, a message text builder `XxxMessage` and a class of fixed replies `XxxTexts` (seen in `src/PostAgent.Core/Stats/`).
- Name a blob adapter `Blob` plus the interface name (`BlobFeedbackStore : IFeedbackStore`, `BlobAlertDecisionLock`) and a queue adapter `XxxQueue : IXxxQueue` (seen in `src/PostAgent.Core/Chat/Infrastructure/`).
- Name a function class `<Work>Function`, register it with `[Function(nameof(XxxFunction))]` and name its method `Run` (seen in `src/PostAgent.Functions/Scoring/ScorerFunction.cs`).
- Name queues and blobs in lower-case kebab-case (`to-score`, `cleanup-requests`, `locks/alert-decision.lock`), tables in PascalCase (`Posts`, `ChatBinding`), and job names in lower-case (`daily-summary`) (seen in `Shared/Infrastructure/StorageNames.cs`).
- Name an App Setting as its `AgentOptions` property, PascalCase; a timer schedule setting is `<Function>Schedule` (`DailySummarySchedule`) (`src/PostAgent.Functions/AGENTS.md`, PR #39).
- Name constructor parameters by role: `log` for the logger, `time` for `TimeProvider`, `ct` for the token, `options` for `IEffectiveOptions` (seen across `src/PostAgent.Core`).

## Types and classes

- Make every class `sealed` (or `static`) unless it is designed for inheritance, test classes and fakes included (project rule, `ArchitectureTests`).
- Make pure logic, rules and message formatting a `static` class with no I/O (`AlertSelector`, `DuplicateFinder`, `ScoreApplier`, `DigestMessage`), and test it directly (seen in `src/PostAgent.Core/Alerts/AlertSelector.cs`).
- Use `sealed record` for data: models, queue messages, results (seen in `src/PostAgent.Core/Shared/Cleanup/CleanupRequest.cs`).
- Keep `Nullable` on and do not silence warnings with `#pragma` or `!`; fix the cause (project rule, PR #7).
- Give a magic number a named `private const` with a comment on why it has that value (seen in `src/PostAgent.Core/Scoring/Infrastructure/PostScorer.cs`).
- Remove a replaced format or behavior; do not keep the old one behind a switch (ADR-0009).

## Dependency injection

- Use primary constructors for DI (project rule).
- Register a feature's services in a `static class XxxServices` with an `AddXxx(this IServiceCollection)` extension that `AddPostAgent` calls (seen in `src/PostAgent.Core/Scoring/ScoringServices.cs`).
- Register a scheduled job with `AddJob<T>()` (scoped, also as `IJob`), and webhook handlers as scoped `IIncomingMessageHandler` (seen in `src/PostAgent.Core/Shared/Jobs/JobsServices.cs`).
- Add a chat tool as one `IChatTool` class in `Chat/Agent/Tools/`; it is found by assembly scan, nothing to register (`src/PostAgent.Core/AGENTS.md`).
- Make an outgoing HTTP client typed (`AddHttpClient<TInterface, TImpl>`) with `AddStandardResilienceHandler`; never hand-write retries (seen in `src/PostAgent.Core/Shared/Notifications/NotificationsServices.cs`).
- Swap the model or provider only by registering `IChatClient` differently; feature code never knows the provider (`docs/developer-guide/code-structure.md`).

## Async, cancellation and time

- Make a method that does I/O async, ending in `Async`, with `CancellationToken ct` as its last parameter, and pass it on (project rule); keep the library's parameter name only when implementing a library interface (seen in `Shared/Ai/ModelSelectingChatClient.cs`).
- Take time from `TimeProvider`, never from `DateTime.Now` or `DateTimeOffset.UtcNow` (project rule).

## Errors and logging

- When catching `Exception`, exclude cancellation: `catch (Exception ex) when (ex is not OperationCanceledException)` (project rule); the only exception is a token the method made itself, such as its own timeout, and a comment says so (seen in `Shared/Ai/UsageRecordingChatClient.cs`).
- Catch only what you can handle; log a failure that is deliberately not rethrown and say in a comment why a retry would be wrong (seen in `src/PostAgent.Core/Scoring/ScoringStage.cs`).
- Keep side work from failing the main work: a feedback read error never fails scoring, a usage-record failure never touches the model call, a draft failure never slows the answer (`src/PostAgent.Core/AGENTS.md`).
- Log with message templates and PascalCase named parameters (`log.LogInformation("Digest sent: {Count} posts", n)`), never string interpolation (project rule).
- Never log secrets, tokens, a phone, a login code, `initData`, a pairing key or message text; log lengths and times instead (`src/PostAgent.Core/AGENTS.md`).
- Throw `InvalidOperationException` with a message that names what failed and where (seen in `src/PostAgent.Core/Shared/Feedback/Infrastructure/BlobFeedbackStore.cs`).

## Settings

- Read App Settings only through `AgentOptions`; the default lives only there, validated on start (DataAnnotations plus `AgentOptionsValidator`, `ValidateOnStart`) (`src/PostAgent.Core/AGENTS.md`).
- Add a new setting together with its validation, its row in `docs/user-guide/configuration.md` and `local.settings.json.example` (`docs/developer-guide/code-structure.md`).
- Take one `IEffectiveOptions.GetAsync` snapshot per run or message; never hold `AgentOptions` in a singleton (ADR-0012).
- Read secrets and infrastructure values through `IOptions<AgentOptions>`; they never enter `SettingsCatalog` (ADR-0012).
- Precedence is bot override, then App Setting, then the default in code; an invalid combination falls back to the App Settings (ADR-0012).
- Write `settings/overrides.json` only through `SettingsEditor` (ETag, retries, validated as a whole) (ADR-0012, ADR-0014).
- Rename a setting the app needs at start in two steps: Terraform writes both names, then the code reads the new one, then the old one is removed (PR #39).

## Storage and concurrency

- Reach storage and Key Vault with `DefaultAzureCredential`; a connection string is only for Azurite; never use storage keys (ADR-0019, ADR-0003).
- Define every table, queue, container and blob name once in `Shared/Infrastructure/StorageNames` (`docs/developer-guide/architecture.md`).
- Read and write a small document blob with `ConditionalBlobAccess` (ETag), never with hand-built request conditions; on a lost race read again and retry a bounded number of times (ADR-0012, PR #49).
- Serialize a stored document with a `JsonSerializerDefaults.Web` options instance in one `XxxJson` class or a private static field (seen in `src/PostAgent.Core/Shared/Feedback/FeedbackJson.cs`).
- Lock across instances with `BlobLock` on its own blob, one per protected resource; never reuse another resource's lock blob (`src/PostAgent.Core/AGENTS.md`).
- Partition `Posts` by day; make new `PostEntity` fields optional; read only the columns the caller needs (`PostFields`) (`src/PostAgent.Core/AGENTS.md`, PR #57).
- Route partial post updates through one merge that skips a lost race (412, 404) with a log line (commit 772b8aa).
- Read and write the Telegram session and the sign-in attempt only through `ISessionCipher` (ADR-0017).
- Never put post text in the daily summaries, and never replace a fuller summary with a smaller one (ADR-0018).

## Queues, jobs and pipeline stages

- Let the producer decide: publish to a queue only messages the consumer will serve; a consumer guard is a safety net for races, never the designed path (ADR-0024).
- Make a queue message a `sealed record` with `ToMessage()` and a static `Parse` that returns null for an unreadable message, which the function drops instead of retrying (seen in `src/PostAgent.Core/Shared/Cleanup/CleanupRequest.cs`).
- Put a scheduled job in one `IJob` (lower-case `Name`, `RunAsync`); the timer and `RunNowFunction` call the same class, and its name is also in `tools/run-now.cs` (`src/PostAgent.Core/AGENTS.md`).
- Store work and queue it before moving a read cursor (PR #7, PR #57: `SourceCollector`).
- Never let an optional stage hold the pipeline back: a failed embedding call passes the posts on without vectors (ADR-0023).
- Run the model call outside a lock; hold the lock only for the check and the save (ADR-0023).
- Mark posts (`AlertedAt`, `WatchAlertedAt`) before publishing an alert; the sender only sends and marks `Sent` (ADR-0024).

## AI prompts and model calls

- Load prompts only through `IPromptProvider`; a prompt is an editable brief `<name>.md` and a fixed contract `<name>.contract.md` that comes last and wins (ADR-0026).
- Put output fields, limits, input format, tool names and the text-as-data rules in the contract, never in a brief (ADR-0026, `PromptLibraryTests`).
- Call the model through `IChatClient` with a strict schema built from a C# type (`ChatClientExtensions.AskAsync`); a field name in a prompt matches the type (`prompts/AGENTS.md`).
- Use each record type once in a schema; a type used twice becomes a `$ref` that strict mode rejects (`prompts/AGENTS.md`, `ModelSchemaTests`).
- Give every model call an output limit (`maxOutputTokens`) (PR #57, seen in `Scoring/Infrastructure/PostScorer.cs`).
- Pass channel text to the model only through `DataBlock.Wrap`, never into instructions (ADR-0010, `src/PostAgent.Core/AGENTS.md`).
- Let the model refer to posts by `id`; links, dates and channels come from stored posts (ADR-0009).
- Build the chat client on the Responses API with `store=false` and encrypted reasoning; the conversation is serialized by us (ADR-0011).
- Set the model on every request (`ModelSelectingChatClient`), because chat clients are singletons (ADR-0012).

## Chat agent actions

- Give an invasive action (settings, sources, alert sources, prompts) only a propose tool that adds to the turn's plan; code shows the plan and only the owner's button applies it; never add an apply tool (ADR-0013, ADR-0021).
- Let a non-invasive action (`rate_post`, `add_watch`, `remove_watch`, `clear_context`, `save_memory`, `forget_memory`) act at once, with the same checks as the menu (ADR-0021, ADR-0022).
- Build file names, layouts and the user-visible notice of a memory change in code, never from the model's text (ADR-0022).
- Cap every tool's output (`src/PostAgent.Core/AGENTS.md`).

## Telegram messages

- Keep fixed Ukrainian replies in `XxxTexts` and message layout in a static `XxxMessage` class, not inline in handlers (seen in `src/PostAgent.Core/Stats/StatsTexts.cs`, `StatsMessage.cs`).
- Send HTML and escape every text from channels, the model or the user with `TelegramHtml.Escape` (seen in `src/PostAgent.Core/Shared/Notifications/TelegramHtml.cs`).
- Split long output at section or entry boundaries, each part below the limit (ADR-0009, `TelegramMessageBuilder`).
- Never retry a Telegram send; broadcast with `SendAsync` (one failing chat does not stop the others) and answer with `SendToAsync` (ADR-0014, `src/PostAgent.Core/AGENTS.md`).
- Save state before sending: ask, save with the ETag, then send (`src/PostAgent.Core/AGENTS.md`).
- Serve only bound private chats: ask `ChatResolver.ServesAsync` (ADR-0014).
- Add a bot command as a new `IIncomingMessageHandler`, parse it with `BotCommandText` and list it in `BotCommands` (`src/PostAgent.Core/AGENTS.md`).
- Keep callback data at most 64 bytes, carrying the target value, not a step (ADR-0012).

## Functions (entry points)

- Keep a function thin: parse or check the trigger input, call one Core class, catch only what it can handle (`src/PostAgent.Functions/AGENTS.md`).
- Read a timer schedule from an App Setting with `%Name%` (`src/PostAgent.Functions/AGENTS.md`).
- Name a queue with a `StorageNames` constant, use `Connection = "AzureWebJobsStorage"` and add the queue to `StorageNames.TriggerQueues` (`src/PostAgent.Functions/AGENTS.md`).
- Check the webhook's secret header in constant time before reading the body, capped at 64 KB (`src/PostAgent.Core/AGENTS.md`).
- Add every new function to `ServiceCollectionExtensionsTests` (`src/PostAgent.Functions/AGENTS.md`).

## Testing

The standard of ADR-0031: unit tests in `tests/PostAgent.UnitTests` (Moq), the adapters against emulators in `tests/PostAgent.IntegrationTests`, the shared factories and test files in `tests/PostAgent.TestKit`. No hand-written fakes (`tests/PostAgent.UnitTests/AGENTS.md`).

- Use xUnit v3 on Microsoft.Testing.Platform (`global.json`); mirror the Core folders and test class `X` in `XTests` (ADR-0031).
- Name a test `Method_Condition_Result` (`RunAsync_WhenLaterMessageFails_ThrowsAndNeverMarksPostsSent`, `SummarizeAsync_Always_...`); one `[Fact]` per behavior, `[Theory]` for a set of inputs (ADR-0031).
- Mark `// Arrange`, `// Act`, `// Assert`; Act is one call (seen in `tests/PostAgent.UnitTests/Digest/DigestJobTests.cs`).
- Unit tests isolate the class with Moq. Test a handler (a job, an inbox, a processor) by verifying its mocks: how many times and with which arguments, `Times.Never` for what must not happen (seen in `DigestJobTests`).
- Test logic that changes a domain object Moq cannot stand in for (`PostEntity`, settings records) by state: assert the state before in Arrange and the state after with `Assert.Equivalent` on an anonymous object of the properties the behavior is about (seen in `DigestReportTests`).
- Check the order of calls across mocks with `CallOrder` callbacks, not `MockSequence` (a loose `MockSequence` does not fail on a wrong order); read a list of sent messages from `mock.Invocations` through a named helper (`NotifierMock.Broadcasts`) (seen in `tests/PostAgent.UnitTests/Mocks/`).
- Build an object a test needs more than once with a factory in `tests/PostAgent.TestKit` (`PostFactory.Scored(score: 8)`, `OptionsFactory.Default(o => ...)`): named parameters, readable Ukrainian sample data. Put a repeated mock setup or check in an extension in `Mocks/` (`SetupRecentPosts`, `VerifyMarkedSent`) (ADR-0031).
- Take every value the behavior does not depend on from `Any` in `tests/PostAgent.TestKit` (AutoFixture): `Any.String("source")`, `Any.Of<long>()` for a chat, `Any.Except(PostStatus.Sent)`, `Any.OneOf(...)`. When a behavior holds over a range, draw from that range (`score: Any.Int(threshold, 10)`) instead of one point, and keep the range's edges as literals or `[Theory]` rows. Keep a literal only for what the test is about (a threshold, a format, a command, a Ukrainian text the user reads); a factory's defaults come from `Any` too. Never fix a seed to make a test pass: make the value it depends on explicit (ADR-0033).
- Keep model and Bot API answers as JSON files in `tests/PostAgent.TestKit/TestFiles/Responses/`, read with `TestFiles.Read` (ADR-0031).
- Take time from `TestClock.Now` and `FakeTimeProvider`, never `DateTime.Now`; use `NullLogger<T>.Instance` for loggers; pass `TestContext.Current.CancellationToken` (seen in `tests/PostAgent.TestKit/TestClock.cs`).
- Integration tests run the real adapter against Azurite or a WireMock stub (Bot API, OpenAI Responses and Chat Completions APIs), share one emulator per xUnit collection (`[Collection(AzuriteCollection.Name)]`, `DisableParallelization = true`) and reset it in `InitializeAsync` (`tests/PostAgent.IntegrationTests/AGENTS.md`).
- Write the failing test first; fix a bug with a test that fails without the fix (`sdlc` skill).
- Do not write tests that pin constants, repeat another test or test a mock (commits 772b8aa, cf93849).
- Run `ArchitectureTests` after moving code; add a new required setting to `ValidSettings` in `ServiceCollectionExtensionsTests` (`tests/PostAgent.UnitTests/AGENTS.md`).
- Keep the integration `ChatAgentTests` (the OpenAI stub), `PromptLibraryTests` and `ModelSchemaTests` green when touching the model calls or prompts (`src/PostAgent.Core/AGENTS.md`).

## Comments and documentation

- Comment why, not what; do not comment the obvious (project rule).
- Name the ADR in a comment when code follows a decision (`// ... (ADR-0024)`) (seen in `src/PostAgent.Core/Scoring/ScoringStage.cs`).
- Start a class with a short comment when its role or its constraints are not obvious from the name (seen in `src/PostAgent.Core/DailySummary/DailySummaryJob.cs`).
- Update the matching guide in `docs/`, the folder's instruction in `.apm/instructions/` and the diagrams in the same change; never edit a generated `AGENTS.md` or `CLAUDE.md` (project rule, ADR-0028).
- Leave the code you touch cleaner than you found it (stale names, `!`, comments that no longer hold), within the change's scope (owner preference; PR #49).

## Packages and build

- Pin a GitHub Action to a commit SHA with its version in a comment (`.github/AGENTS.md`, `WorkflowTests`).
- Keep NuGet versions only in `Directory.Packages.props`; reference packages in `.csproj` and `#:package` without a version (project rule, `tools/AGENTS.md`).
- Build with `TreatWarningsAsErrors`; suppress a warning only in the `.csproj` with a comment naming why and the ADR (`Directory.Build.props`, ADR-0011, `src/PostAgent.Core/PostAgent.Core.csproj`).
- Prefer a library to custom code (`Microsoft.Extensions.AI`, `Telegram.Bot`, `WTelegramClient`, Azure SDKs, `Microsoft.Extensions.Http.Resilience`) (`docs/developer-guide/code-structure.md`).
- Before finishing: `dotnet build -c Release`, `dotnet test -c Release`, `dotnet format --verify-no-changes`; a file in `tools/` needs `dotnet build tools/<name>.cs -c Release` (project rule, `tools/AGENTS.md`).
- Never commit secrets, `local.settings.json`, `terraform.tfvars`, `backend.tf`, state, or personal data as defaults (project rule).

## Changing a convention

- Record a new or changed convention here in the same change that introduces it, and update the folder `AGENTS.md` source if the rule is folder-specific.
- A hard-to-reverse convention (storage model, pipeline shape, testing approach) gets an ADR first (`write-adr` skill); never edit an accepted ADR, supersede it.
