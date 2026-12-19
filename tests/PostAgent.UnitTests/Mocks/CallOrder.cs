namespace PostAgent.UnitTests.Mocks;

// The order in which calls on several mocks happened, for behavior that depends on it ("mark the posts only after the last message").
public sealed class CallOrder
{
    private readonly List<string> _calls = [];

    public IReadOnlyList<string> Calls => _calls;

    public void Add(string call) => _calls.Add(call);
}
