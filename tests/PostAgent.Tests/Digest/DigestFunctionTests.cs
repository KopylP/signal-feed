using System.Reflection;
using Microsoft.Azure.Functions.Worker;
using PostAgent.Digest;

namespace PostAgent.Tests.Digest;

public class DigestFunctionTests
{
    [Fact]
    public void A_failed_digest_is_retried_the_same_morning()
    {
        var retry = typeof(DigestFunction).GetMethod(nameof(DigestFunction.Run))?.GetCustomAttribute<FixedDelayRetryAttribute>();

        Assert.NotNull(retry);
        Assert.Equal(3, retry.MaxRetryCount);
    }
}
