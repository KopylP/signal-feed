using AutoFixture;
using AutoFixture.Kernel;

namespace PostAgent.TestKit;

// Values a test does not depend on, from AutoFixture (ADR-0033): a new one on every run, so a test shows it holds for any such value,
// not for one literal that happens to pass. A literal stays where the behavior is about that value (a threshold, a format, a command).
public static class Any
{
    // A Fixture is not safe to share across threads, and xUnit runs test classes in parallel.
    private static readonly ThreadLocal<Fixture> Fixtures = new(() => new Fixture());

    private static Fixture Current => Fixtures.Value ?? throw new InvalidOperationException("The AutoFixture fixture of this thread was not created.");

    // Any value of T: a positive number, an enum member, a Guid, a date, a record with every property filled.
    public static T Of<T>() => Current.Create<T>();

    // A unique string; the prefix only makes a failure message easier to read ("source3f2a...").
    public static string String(string prefix = "") => prefix + Current.Create<string>();

    // A text of exactly this length: for rules that look at a text's size (the shortest post kept, a message limit).
    public static string Text(int length) =>
        string.Concat(Enumerable.Range(0, (length / 32) + 1).Select(_ => Current.Create<Guid>().ToString("N")))[..length];

    // A number from min to max, both included: for a behavior that holds over a whole range ("any score at or above the threshold").
    public static int Int(int min, int max) => InRange(min, max);

    public static long Long(long min, long max) => InRange(min, max);

    public static double Double(double min, double max) => InRange(min, max);

    // Any of the given values: for a behavior that is the same for each of them.
    public static T OneOf<T>(params T[] values) => values[Int(0, values.Length - 1)];

    // Any value of T but the given ones: another chat, another status.
    public static T Except<T>(params T[] excluded)
    {
        var value = Of<T>();
        while (excluded.Contains(value))
        {
            value = Of<T>();
        }

        return value;
    }

    private static T InRange<T>(T min, T max)
        where T : IComparable<T>
    {
        if (min.CompareTo(max) == 0)
        {
            return min;
        }

        return (T)new SpecimenContext(Current).Resolve(new RangedNumberRequest(typeof(T), min, max));
    }
}
