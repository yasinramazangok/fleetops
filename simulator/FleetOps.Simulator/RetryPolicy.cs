using System.Net;

/// <summary>
/// When to resend a telemetry message (always the same messageId, so a resend is safe: the backend is idempotent).
/// Network errors, timeouts and 5xx are retried with a short backoff; 4xx never is (resending would not help).
/// </summary>
internal static class RetryPolicy
{
    public const int MaxRetries = 3;

    private static readonly TimeSpan[] Backoff =
    [
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
    ];

    /// <summary>Backoff of 0.5 s, 1 s, 2 s for a network error, timeout or 5xx; no retry for 4xx or after the third retry.</summary>
    /// <param name="retriesSoFar">How many retries of this message have already been made.</param>
    /// <param name="status">The response status, or null for a network error or timeout.</param>
    /// <returns>How long to wait before the next retry, or null to stop.</returns>
    public static TimeSpan? DelayBeforeRetry(int retriesSoFar, HttpStatusCode? status)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(retriesSoFar);

        var transient = status is null || (int)status >= 500;
        return transient && retriesSoFar < MaxRetries ? Backoff[retriesSoFar] : null;
    }
}
