using System.Diagnostics;
using System.Net;

namespace TimeoutRetryLab;

/// <summary>
/// Fake upstream (stands in for a CRM API). The first <see cref="HangingAttempts"/> attempts
/// hang until cancelled or until <see cref="HangFor"/> elapses; later attempts answer 200 at once.
/// Records every attempt so tests can assert how many times the pipeline actually called out.
/// </summary>
public sealed class FlakyUpstreamHandler : HttpMessageHandler
{
    private int _attempts;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<string> _log = new();

    public int HangingAttempts { get; init; } = 1;
    public TimeSpan HangFor { get; init; } = TimeSpan.FromSeconds(30);

    public int Attempts => Volatile.Read(ref _attempts);
    public IReadOnlyList<string> Log { get { lock (_log) return _log.ToArray(); } }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var n = Interlocked.Increment(ref _attempts);
        var started = _clock.ElapsedMilliseconds;
        if (n <= HangingAttempts)
        {
            try
            {
                await Task.Delay(HangFor, ct);
            }
            catch (OperationCanceledException)
            {
                Record($"attempt {n}: started t={started}ms, cancelled t={_clock.ElapsedMilliseconds}ms");
                throw;
            }
        }
        Record($"attempt {n}: started t={started}ms, 200 OK t={_clock.ElapsedMilliseconds}ms");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"name\":\"Sample Contact\"}") };
    }

    private void Record(string line) { lock (_log) _log.Add(line); }
}
