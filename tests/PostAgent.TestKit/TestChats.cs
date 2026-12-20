namespace PostAgent.TestKit;

public static class TestChats
{
    // The owner's private chat that most tests talk to: any chat id, the same for the whole test run (ADR-0033).
    public static readonly long Owner = Any.Of<long>();

    // A chat other than the owner's.
    public static long Other() => Any.Except(Owner);
}
