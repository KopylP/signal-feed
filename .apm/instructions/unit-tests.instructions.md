---
description: "Rules for the unit test project (Moq)"
applyTo: "tests/PostAgent.UnitTests/**"
---

# tests/PostAgent.UnitTests

xUnit v3 and Moq (ADR-0031). Folders mirror the features in `src/PostAgent.Core`; the function classes of `src/PostAgent.Functions` are tested in the same feature folder.
Run: `dotnet test --project tests/PostAgent.UnitTests`. The full standard with examples: `docs/developer-guide/code-conventions.md` ("Testing").

## Rules

- `ArchitectureTests` enforces the rules the compiler does not (`Shared/` never references a feature; Core has no Functions host reference; every `[Function]` class is in the host; every class is sealed, static or abstract): run it after moving code.
- `ServiceCollectionExtensionsTests` builds the app as `Program.cs` does from `ValidSettings`: a new required setting goes there, a new function into its list.
- Class `X` is tested in `XTests`; a test is named `Method_Condition_Result` (`RunAsync_WhenSummarizerFails_SendsPlainDigestWithScoringReasonAndMarksPostsSent`).
- `// Arrange`, `// Act`, `// Assert`; Act is one call. `[Theory]` for a set of inputs.
- A handler (job, inbox, processor) is tested by its mocks: `Verify` with exact arguments and `Times.Once` / `Times.Never`. Order across mocks: `CallOrder` callbacks, never `MockSequence`.
- Logic that changes a domain object Moq cannot stand in for is tested by state: the state before in Arrange, the state after with `Assert.Equivalent` on an anonymous object.
- An object built more than once comes from a factory in `tests/PostAgent.TestKit` (`PostFactory`, `OptionsFactory`, `ChatResolverFactory`, ...); add one there rather than a private builder copied between classes.
- A value the behavior does not depend on comes from `Any` (AutoFixture, ADR-0033): `Any.String("source")`, `Any.Of<long>()`; a behavior that holds over a range draws from it (`Any.Int(threshold, 10)`). Literals only for what the test is about; edges as `[Theory]` rows.
- A repeated mock setup or check is an extension in `Mocks/` (`PostRepositoryMock.SetupRecentPosts`, `NotifierMock.Broadcasts`).
- Model answers are JSON files in `tests/PostAgent.TestKit/TestFiles/Responses/`, read with `TestFiles.Read`.
- Time: `TestClock.Now` and `FakeTimeProvider`, never `DateTime.Now`. Loggers: `NullLogger<T>.Instance`. Tokens: `TestContext.Current.CancellationToken`.
- `Login/LoginSrpTests` and `Login/LoginPageTests` run the Mini App's JavaScript under Node.js (on every GitHub runner); they fail without `node` on the PATH.
- No network, Docker or Azure here: an adapter's real behavior is tested in `tests/PostAgent.IntegrationTests`.
- Fix a bug together with a test that fails without the fix.
- Every class is sealed, static or abstract (`TestConventionsTests`).
