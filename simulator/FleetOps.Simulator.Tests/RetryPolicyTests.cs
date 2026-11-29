using System.Net;

/// <summary>Retry rules: network errors, timeouts and 5xx retried three times with backoff; 4xx and success never.</summary>
public sealed class RetryPolicyTests
{
    public static TheoryData<HttpStatusCode?> Transient => new()
    {
        null, // network error or timeout
        HttpStatusCode.InternalServerError,
        HttpStatusCode.BadGateway,
        HttpStatusCode.ServiceUnavailable,
    };

    [Theory]
    [MemberData(nameof(Transient))]
    public void Transient_failures_are_retried_three_times_with_backoff(HttpStatusCode? status)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(500), RetryPolicy.DelayBeforeRetry(0, status));
        Assert.Equal(TimeSpan.FromSeconds(1), RetryPolicy.DelayBeforeRetry(1, status));
        Assert.Equal(TimeSpan.FromSeconds(2), RetryPolicy.DelayBeforeRetry(2, status));
        Assert.Null(RetryPolicy.DelayBeforeRetry(3, status));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public void Client_errors_are_never_retried(HttpStatusCode status)
    {
        Assert.Null(RetryPolicy.DelayBeforeRetry(0, status));
    }

    [Fact]
    public void Success_is_not_retried()
    {
        Assert.Null(RetryPolicy.DelayBeforeRetry(0, HttpStatusCode.OK));
    }
}
