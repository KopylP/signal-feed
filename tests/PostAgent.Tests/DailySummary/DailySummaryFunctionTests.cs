using System.Reflection;
using Microsoft.Azure.Functions.Worker;
using PostAgent.DailySummary;

namespace PostAgent.Tests.DailySummary;

public class DailySummaryFunctionTests
{
    [Fact]
    public void A_failed_summary_is_retried_so_the_cleanup_is_not_held_back_a_day()
    {
        var retry = typeof(DailySummaryFunction).GetMethod(nameof(DailySummaryFunction.Run))?.GetCustomAttribute<FixedDelayRetryAttribute>();

        Assert.NotNull(retry);
        Assert.Equal(3, retry.MaxRetryCount);
    }
}
