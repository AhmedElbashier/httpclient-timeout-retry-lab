extern alias PollyV7;
using Microsoft.Extensions.DependencyInjection;
using Polly.Extensions.Http;
using PollyV7::Polly;
using PollyV7::Polly.Timeout;

namespace TimeoutRetryLab;

/// <summary>
/// Four ways to wire "timeout + retry" on a typed/named HttpClient. Same budget everywhere:
/// 2 s for the whole call, 500 ms per attempt where a per-attempt timeout exists, up to 3 retries.
/// </summary>
public static class Scenarios
{
    public const string ClientName = "crm";
    public static readonly TimeSpan TotalBudget = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan AttemptTimeout = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan BaseDelay = TimeSpan.FromMilliseconds(200);
    public const int RetryCount = 3;

    public static readonly IReadOnlyDictionary<string, Action<IHttpClientBuilder>> All =
        new Dictionary<string, Action<IHttpClientBuilder>>
        {
            ["A: HttpClient.Timeout + retry"] = ClientTimeoutPlusRetry,
            ["B: timeout policy OUTSIDE retry"] = TimeoutOutsideRetry,
            ["C: retry OUTSIDE per-attempt timeout"] = RetryOutsidePerAttemptTimeout,
            ["D: AddStandardResilienceHandler"] = StandardResilienceHandler,
        };

    /// <summary>Retry policy shaped like a typical template: transient HTTP errors + 429, exponential backoff.</summary>
    public static IAsyncPolicy<HttpResponseMessage> Retry(bool alsoRetryTimeouts) =>
        (alsoRetryTimeouts
            ? HttpPolicyExtensions.HandleTransientHttpError().Or<TimeoutRejectedException>()
            : HttpPolicyExtensions.HandleTransientHttpError())
        .OrResult(r => (int)r.StatusCode == 429)
        .WaitAndRetryAsync(RetryCount, attempt => TimeSpan.FromMilliseconds(BaseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1)));

    // A: the common setup. HttpClient.Timeout wraps the ENTIRE handler pipeline, retries included.
    public static void ClientTimeoutPlusRetry(IHttpClientBuilder b)
    {
        b.ConfigureHttpClient(c => c.Timeout = TotalBudget);
        b.AddPolicyHandler(Retry(alsoRetryTimeouts: true));
    }

    // A2: "just retry TaskCanceledException too". Does not help: the token HttpClient passed down is already cancelled.
    public static void ClientTimeoutPlusRetryOnCancellation(IHttpClientBuilder b)
    {
        b.ConfigureHttpClient(c => c.Timeout = TotalBudget);
        b.AddPolicyHandler(HttpPolicyExtensions.HandleTransientHttpError()
            .Or<TaskCanceledException>()
            .WaitAndRetryAsync(RetryCount, attempt => TimeSpan.FromMilliseconds(BaseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1))));
    }

    // B: handlers run in registration order, outermost first. Timeout registered first = one timeout for all attempts.
    public static void TimeoutOutsideRetry(IHttpClientBuilder b)
    {
        b.ConfigureHttpClient(c => c.Timeout = Timeout.InfiniteTimeSpan);
        b.AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(TotalBudget));
        b.AddPolicyHandler(Retry(alsoRetryTimeouts: true));
    }

    // C: retry first (outer), per-attempt timeout second (inner); HttpClient.Timeout becomes the total budget.
    public static void RetryOutsidePerAttemptTimeout(IHttpClientBuilder b)
    {
        b.ConfigureHttpClient(c => c.Timeout = TotalBudget);
        b.AddPolicyHandler(Retry(alsoRetryTimeouts: true));
        b.AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(AttemptTimeout));
    }

    // D: Microsoft.Extensions.Http.Resilience (Polly v8): total timeout -> retry -> circuit breaker -> attempt timeout.
    public static void StandardResilienceHandler(IHttpClientBuilder b)
    {
        // Leave HttpClient.Timeout above the pipeline's own total timeout so it never fires first.
        b.ConfigureHttpClient(c => c.Timeout = TotalBudget + TimeSpan.FromSeconds(1));
        b.AddStandardResilienceHandler(o =>
        {
            o.TotalRequestTimeout.Timeout = TotalBudget;
            o.AttemptTimeout.Timeout = AttemptTimeout;
            o.Retry.MaxRetryAttempts = RetryCount;
            o.Retry.Delay = BaseDelay;
            o.Retry.UseJitter = false;
            o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
        });
    }

    /// <summary>Builds a client for a scenario on top of the given fake upstream.</summary>
    public static (HttpClient Client, ServiceProvider Provider) Build(Action<IHttpClientBuilder> configure, HttpMessageHandler upstream)
    {
        var services = new ServiceCollection();
        var builder = services.AddHttpClient(ClientName, c => c.BaseAddress = new Uri("http://crm.test/"))
            .ConfigurePrimaryHttpMessageHandler(() => upstream);
        configure(builder);
        var sp = services.BuildServiceProvider();
        return (sp.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName), sp);
    }
}
