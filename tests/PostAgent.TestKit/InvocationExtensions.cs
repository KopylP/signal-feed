using Moq;

namespace PostAgent.TestKit;

public static class InvocationExtensions
{
    // The argument a mocked call received at this position, typed; Moq keeps it as object?.
    public static T Argument<T>(this IInvocation invocation, int index) => (T)invocation.Arguments[index]!;
}
