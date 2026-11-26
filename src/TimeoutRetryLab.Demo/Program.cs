using System.Runtime.InteropServices;
using TimeoutRetryLab;

Console.WriteLine($"Upstream: attempt 1 hangs (30 s), attempt 2+ returns 200 immediately.");
Console.WriteLine($"Budget: total {Scenarios.TotalBudget.TotalMilliseconds} ms, per-attempt {Scenarios.AttemptTimeout.TotalMilliseconds} ms (C, D), {Scenarios.RetryCount} retries, base delay {Scenarios.BaseDelay.TotalMilliseconds} ms");
Console.WriteLine($"Runtime: .NET {Environment.Version} on {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})");
Console.WriteLine();
Console.WriteLine($"{"Scenario",-38} {"Outcome",-26} {"Attempts",8} {"Elapsed",9}");
Console.WriteLine(new string('-', 84));
var results = new List<ScenarioResult>();
foreach (var (name, configure) in Scenarios.All)
{
    var r = await ScenarioRunner.RunAsync(name, configure);
    results.Add(r);
    Console.WriteLine($"{r.Name,-38} {r.Outcome,-26} {r.Attempts,8} {r.ElapsedMs,7} ms");
}
Console.WriteLine();
foreach (var r in results)
{
    Console.WriteLine(r.Name);
    foreach (var line in r.Log) Console.WriteLine($"  {line}");
}
