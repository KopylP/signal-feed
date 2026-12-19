---
description: "Rules for the old test project (hand-written fakes), being migrated"
applyTo: "tests/PostAgent.Tests/**"
---

# tests/PostAgent.Tests

The old tests on hand-written fakes, migrated to `tests/PostAgent.UnitTests` and `tests/PostAgent.IntegrationTests` feature by feature and then removed (ADR-0031).
**Add no new test here.** When you change a feature, move its tests to the new projects in the same commit, or at least add the new tests there.

xUnit v3. Folders mirror the features in `src/PostAgent.Core` (the function classes of `src/PostAgent.Functions` are tested in the same feature folder). Run: `dotnet test -c Release`.

## Rules

- The tests here use the hand-written fakes in `Fakes/` (`InMemoryPostRepository`, `RecordingNotifier`, `FakeChatClient`, etc.); a fake nobody uses after a migration is deleted. New code is tested with Moq in the new projects, not with a new fake.
- Time comes from `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`) and shared data from `TestData`, never from `DateTime.Now`.
- Test names here are sentences in `Snake_case`; a migrated test takes the `Method_Condition_Result` name of the new projects. One `[Fact]` checks one behavior; use `[Theory]` for a set of inputs.
- Test pure logic directly, and test jobs through `RunAsync` (and the thin functions such as `RunNowFunction` through `Run`) with fakes, with no network or Azure.
- `CompositionTests` checks that the app builds from valid settings. Add a new required parameter to `ValidSettings`, otherwise that test fails.
- Fix a bug together with a test that fails without the fix.
- `LoginSrpTests` and `LoginPageTests` run the Mini App's JavaScript under Node.js (on every GitHub runner); they fail without `node` on the PATH.
- `ArchitectureTests` enforces the rules the compiler does not (`Shared/` never references a feature; `PostAgent.Core` has no Functions host reference; every `[Function]` class is in the host; every class is sealed, static or abstract). Run it after moving code.
