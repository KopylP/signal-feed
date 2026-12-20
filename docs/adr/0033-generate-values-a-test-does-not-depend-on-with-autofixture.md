# Generate the values a test does not depend on with AutoFixture

- Status: Accepted
- Date: 2026-12-20
- Deciders: Maintainer

## Context

After the move to the standard of [ADR-0031](0031-test-with-moq-and-emulators.md) (2026-12-19) the unit and integration tests fill every value by hand: ids (`"src_1"`, chat `42`), sources, texts, error messages, scores (`9` for "a high score"), times.
Most of these values do not matter to the behavior under test, but a reader cannot tell which do, and a test that passes for `score: 9` says nothing about `score: 7` when the rule is "at or above the threshold".
Literals also hide accidental coupling: a test can pass only because two unrelated defaults happen to be equal.
The owner asked (2026-12-20) to generate the values that do not matter and to check a range where a behavior holds for any value in it, and named AutoFixture.

## Decision

We take the values a test does not depend on from `Any` in `tests/PostAgent.TestKit`, a thin layer over AutoFixture (`Any.String`, `Any.Of<T>`, `Any.Int(min, max)`, `Any.OneOf`, `Any.Except`), and the factories in the kit use it for their defaults.
A literal stays only where the behavior is about that value (a threshold's edge, a format, a command, a Ukrainian text the user reads); a behavior that holds over a range draws its value from that range.

## Options considered

- **Keep hand-written literals**: deterministic and easy to read; but every value looks important, ranges are tested at one point, and hidden coupling survives.
- **AutoFixture behind a small `Any` facade (chosen)**: a known library the owner asked for; the test still reads Arrange-first and names what is arbitrary; values change every run, so a test that depends on one by accident fails.
- **AutoFixture's `[AutoData]` and `AutoMoq` attributes**: least code, but the values and mocks move into the test's parameters, against the explicit Arrange of ADR-0031, and `AutoFixture.Xunit3` is still at its first stable release.
- **Bogus**: realistic fake data (names, addresses), which this domain does not need; ranges and "any other value" are hand-written there too.
- **`Random.Shared` in the tests**: no package, but every test reinvents ranges, strings and enum picks.

## Consequences

- A test can fail on one run and pass on the next when it secretly depends on a generated value; the fix is to make that value explicit, never to fix the seed.
- Failure messages show the generated values (`Assert.Equal` prints both sides), which is enough to reproduce a failure with a literal.
- The boundaries of a rule (`threshold - 1`, `threshold`) stay as `[Theory]` rows or literals: randomness covers the inside of a range, not its edges.
- Revisit if flaky failures from generated values start costing more than the hidden couplings they catch.

## Updates

<!-- Append dated notes only (YYYY-MM-DD: note). Never rewrite the sections above after acceptance. -->
