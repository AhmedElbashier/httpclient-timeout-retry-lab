# httpclient-timeout-retry-lab

A tiny .NET 8 lab that shows why **where you put the timeout** decides whether your HttpClient retry policy ever runs.

Same fake upstream in every scenario: attempt 1 hangs, attempt 2 answers `200` immediately. Same budget: 2 s for the whole call, 500 ms per attempt (where a per-attempt timeout exists), 3 retries, 200 ms base backoff.

| Scenario | Wiring | Result on my run |
|---|---|---|
| A | `HttpClient.Timeout = 2s` + `AddPolicyHandler(retry)` | `TaskCanceledException`, 1 attempt, ~2006 ms |
| A2 (test only) | same as A, retry also handles `TaskCanceledException` | still `TaskCanceledException`, 1 attempt (see tests) |
| B | `AddPolicyHandler(timeout 2s)` **then** `AddPolicyHandler(retry)` | `TimeoutRejectedException`, 1 attempt, ~2000 ms |
| C | `AddPolicyHandler(retry)` **then** `AddPolicyHandler(timeout 500ms)`, `HttpClient.Timeout = 2s` | `200 OK`, 2 attempts, ~705 ms |
| D | `AddStandardResilienceHandler` (`AttemptTimeout` 500 ms, `TotalRequestTimeout` 2 s) | `200 OK`, 2 attempts, ~742 ms |

Numbers are from one run on a Linux x64 dev box (.NET 8.0.34); see [`docs/demo-output.txt`](docs/demo-output.txt) and [`docs/test-output.txt`](docs/test-output.txt). Your timings will differ slightly; the attempt counts will not.

![timeline](docs/timeline.png)

## Run it

Requires the .NET 8 SDK.

```bash
dotnet test -c Release                                # 7 xUnit tests
dotnet run -c Release --project src/TimeoutRetryLab.Demo
```

Re-render the charts from a fresh demo run (needs Python 3 + matplotlib):

```bash
dotnet run -c Release --project src/TimeoutRetryLab.Demo > docs/demo-output.txt
python3 docs/render_timeline.py
```

## Layout

- `src/TimeoutRetryLab/Scenarios.cs` — the four wirings, side by side
- `src/TimeoutRetryLab/FlakyUpstreamHandler.cs` — fake upstream that hangs on the first N attempts and logs every attempt
- `tests/TimeoutRetryLab.Tests` — asserts attempt counts, outcomes and loose time bounds for each scenario, plus "upstream always hangs" cases
- `docs/` — real run output and rendered charts

Note: `Microsoft.Extensions.Http.Polly` (Polly v7) and `Microsoft.Extensions.Http.Resilience` (Polly.Core v8) both define `Polly.Timeout.TimeoutRejectedException`. This project uses an `extern alias` (`PollyV7`) so both can live in one project. In a real app, pick one.

## Links

- Article: https://dev.to/ahmedhex/your-httpclient-retry-policy-probably-never-retried-a-hung-request-8a4
- Author: [Ahmed Elbashier](https://github.com/AhmedElbashier) · [portfolio](https://ahmedelbashier-portfolio.netlify.app/)

MIT licensed.
