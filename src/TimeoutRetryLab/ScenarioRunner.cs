using System.Diagnostics;

namespace TimeoutRetryLab;

public sealed record ScenarioResult(string Name, string Outcome, int Attempts, long ElapsedMs, IReadOnlyList<string> Log);

public static class ScenarioRunner
{
    public static async Task<ScenarioResult> RunAsync(string name, Action<Microsoft.Extensions.DependencyInjection.IHttpClientBuilder> configure,
        int hangingAttempts = 1, TimeSpan? hangFor = null)
    {
        var upstream = new FlakyUpstreamHandler { HangingAttempts = hangingAttempts, HangFor = hangFor ?? TimeSpan.FromSeconds(30) };
        var (client, sp) = Scenarios.Build(configure, upstream);
        await using var _ = sp;
        var sw = Stopwatch.StartNew();
        string outcome;
        try
        {
            using var res = await client.GetAsync("contacts/lookup?phone=%2B10000000000");
            outcome = $"{(int)res.StatusCode} {res.StatusCode}";
        }
        catch (Exception ex)
        {
            outcome = ex.GetType().Name;
        }
        sw.Stop();
        return new ScenarioResult(name, outcome, upstream.Attempts, sw.ElapsedMilliseconds, upstream.Log);
    }
}
