namespace PostAgent.TestKit;

// The moment every test runs at; FakeTimeProvider starts here.
public static class TestClock
{
    public static readonly DateTimeOffset Now = new(2026, 11, 24, 8, 0, 0, TimeSpan.Zero);
}
