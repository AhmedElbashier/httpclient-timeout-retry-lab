using TimeoutRetryLab;

namespace TimeoutRetryLab.Tests;

public class TimeoutPlacementTests
{
    [Fact]
    public async Task A_HttpClientTimeout_cancels_the_retry_loop_after_one_attempt()
    {
        var r = await ScenarioRunner.RunAsync("A", Scenarios.ClientTimeoutPlusRetry);
        Assert.Equal(1, r.Attempts);
        Assert.Equal(nameof(TaskCanceledException), r.Outcome);
        Assert.InRange(r.ElapsedMs, 1900, 4000);
    }

    [Fact]
    public async Task A2_Retrying_TaskCanceledException_still_gets_one_attempt()
    {
        var r = await ScenarioRunner.RunAsync("A2", Scenarios.ClientTimeoutPlusRetryOnCancellation);
        Assert.Equal(1, r.Attempts);
        Assert.Equal(nameof(TaskCanceledException), r.Outcome);
        Assert.InRange(r.ElapsedMs, 1900, 4000);
    }

    [Fact]
    public async Task B_Timeout_policy_registered_before_retry_is_a_total_timeout()
    {
        var r = await ScenarioRunner.RunAsync("B", Scenarios.TimeoutOutsideRetry);
        Assert.Equal(1, r.Attempts);
        Assert.Equal("TimeoutRejectedException", r.Outcome);
        Assert.InRange(r.ElapsedMs, 1900, 4000);
    }

    [Fact]
    public async Task C_Per_attempt_timeout_inside_retry_recovers_on_second_attempt()
    {
        var r = await ScenarioRunner.RunAsync("C", Scenarios.RetryOutsidePerAttemptTimeout);
        Assert.Equal(2, r.Attempts);
        Assert.Equal("200 OK", r.Outcome);
        Assert.InRange(r.ElapsedMs, 650, 1900); // 500 ms attempt timeout + 200 ms backoff + overhead
    }

    [Fact]
    public async Task D_Standard_resilience_handler_recovers_on_second_attempt()
    {
        var r = await ScenarioRunner.RunAsync("D", Scenarios.StandardResilienceHandler);
        Assert.Equal(2, r.Attempts);
        Assert.Equal("200 OK", r.Outcome);
        Assert.InRange(r.ElapsedMs, 650, 1900);
    }

    [Fact]
    public async Task C_Upstream_that_always_hangs_still_respects_the_total_budget()
    {
        var r = await ScenarioRunner.RunAsync("C-always-hangs", Scenarios.RetryOutsidePerAttemptTimeout, hangingAttempts: int.MaxValue);
        Assert.Equal(nameof(TaskCanceledException), r.Outcome);
        Assert.InRange(r.ElapsedMs, 1900, 4000);
        Assert.InRange(r.Attempts, 2, 4); // 500 + 200 + 500 + 400 + ... gets cut at 2 s
    }

    [Fact]
    public async Task D_Upstream_that_always_hangs_stops_at_TotalRequestTimeout()
    {
        var r = await ScenarioRunner.RunAsync("D-always-hangs", Scenarios.StandardResilienceHandler, hangingAttempts: int.MaxValue);
        Assert.Equal("TimeoutRejectedException", r.Outcome);
        Assert.InRange(r.ElapsedMs, 1900, 4000);
        Assert.InRange(r.Attempts, 2, 4);
    }
}
