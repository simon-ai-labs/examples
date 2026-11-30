namespace StatisticsServices.Samples.Services;

/// <summary>
/// Spaces the requests of all clients that share it so the subscription's limit is not exceeded (the service
/// answers <c>429 rate_limited</c> above 60 requests per minute). REST and MCP share one instance, because they
/// share one limit. Nothing is retried: a request the service refused is reported as it was answered.
/// </summary>
public sealed class RequestPacingHandler(int requestsPerMinute) : DelegatingHandler(new HttpClientHandler())
{
    private readonly TimeSpan _interval = TimeSpan.FromMinutes(1) / Math.Max(1, requestsPerMinute);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _next = TimeProvider.System.GetTimestamp();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var wait = TimeProvider.System.GetElapsedTime(TimeProvider.System.GetTimestamp(), _next);
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken);
            }

            _next = TimeProvider.System.GetTimestamp() + (long)(_interval.TotalSeconds * TimeProvider.System.TimestampFrequency);
        }
        finally
        {
            _gate.Release();
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
