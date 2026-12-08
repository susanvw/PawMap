using System.Net;

/// <summary>Spec 0006: rate limits.</summary>
public class RateLimitTests
{
    [Fact]
    public async Task Reports_over_the_limit_get_429_with_retry_after()
    {
        await using var factory = new PawMapFactory(new() { ["RateLimits:ReportsPer10Minutes"] = "2" });
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);

        var limited = await client.PostAsync("/found-pets", Helpers.ReportForm());
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);

        // Reading still works.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/found-pets")).StatusCode);
    }

    [Fact]
    public async Task Daily_report_limit_applies_too()
    {
        await using var factory = new PawMapFactory(new() { ["RateLimits:ReportsPerDay"] = "1" });
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);
    }

    [Fact]
    public async Task Reads_are_limited_but_health_is_not()
    {
        await using var factory = new PawMapFactory(new() { ["RateLimits:ReadsPerMinute"] = "2" });
        var client = factory.CreateClient();

        await client.GetAsync("/found-pets");
        await client.GetAsync("/found-pets");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/found-pets")).StatusCode);

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        }
    }

    [Fact]
    public async Task Limits_are_per_client_ip()
    {
        await using var factory = new PawMapFactory(new() { ["RateLimits:ReportsPer10Minutes"] = "1" });

        var first = factory.CreateClient();
        first.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.1");
        var second = factory.CreateClient();
        second.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.2");

        Assert.Equal(HttpStatusCode.Created, (await first.PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await first.PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await second.PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);
    }
}
