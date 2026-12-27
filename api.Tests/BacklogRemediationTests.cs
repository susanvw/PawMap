using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

/// <summary>Spec 0016: backlog remediation.</summary>
public class BacklogRemediationTests
{
    private const string Device = "device-aaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string Webhook = "https://hooks.example/secret-path";

    private static HttpClient ClientFor(PawMapFactory factory, string deviceId = Device)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Device-Id", deviceId);
        return client;
    }

    private static async Task<HttpStatusCode> FlagAsync(HttpClient client, int id, int person, string reason = "Spam")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/found-pets/{id}/flags")
        {
            Content = JsonContent.Create(new { reason, deviceId = $"person-{person}" }),
        };
        request.Headers.Add("X-Forwarded-For", $"203.0.113.{person}");
        return (await client.SendAsync(request)).StatusCode;
    }

    // SEC-008
    [Fact]
    public async Task List_says_there_are_contact_details_but_only_a_single_report_has_them()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        var with = await Helpers.SeedAsync(factory, contactPhone: "0215550100");
        var without = await Helpers.SeedAsync(factory);
        await Helpers.SeedAsync(factory, contactPhone: "0215550100", createdAt: DateTimeOffset.UtcNow.AddDays(-31));

        var text = await client.GetStringAsync("/found-pets?since=2020-01-01T00:00:00Z");
        Assert.DoesNotContain("0215550100", text);
        var listed = JsonSerializer.Deserialize<JsonElement[]>(text)!;
        Assert.Equal([with.Id], listed.Where(p => p.GetProperty("hasContact").GetBoolean()).Select(p => p.GetProperty("id").GetInt32()));

        Assert.Equal("0215550100", (await client.GetFromJsonAsync<JsonElement>($"/found-pets/{with.Id}")).GetProperty("contactPhone").GetString());
        Assert.False((await client.GetFromJsonAsync<JsonElement>($"/found-pets/{without.Id}")).GetProperty("hasContact").GetBoolean());
    }

    // OPS-012
    [Fact]
    public async Task Hiding_a_report_sends_one_alert_even_after_a_failed_try()
    {
        var webhook = new FakeWebhook(HttpStatusCode.InternalServerError, HttpStatusCode.OK);
        await using var factory = FactoryWith(webhook);
        var client = factory.CreateClient();
        var pet = await Helpers.SeedAsync(factory);

        // The last flags arrive together, but only one of them hides the report.
        await FlagAsync(client, pet.Id, 1);
        await Task.WhenAll(Enumerable.Range(2, 4).Select(i => FlagAsync(client, pet.Id, i)));

        await webhook.WaitForAsync(2);
        await Task.Delay(300); // Long enough for a wrong extra message to arrive.
        Assert.Equal(2, webhook.Bodies.Count); // The failed try and the repeat.
        Assert.All(webhook.Bodies, body => Assert.Contains($"report {pet.Id} ", body));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_broken_webhook_does_not_affect_flagging_and_its_address_is_not_logged()
    {
        var webhook = new FakeWebhook { Error = new HttpRequestException($"Could not reach {Webhook}") };
        var logs = new LogCollector();
        await using var factory = FactoryWith(webhook, logs);
        var client = factory.CreateClient();
        var pet = await Helpers.SeedAsync(factory);

        for (var i = 1; i <= 3; i++) Assert.Equal(HttpStatusCode.NoContent, await FlagAsync(client, pet.Id, i));
        await logs.WaitForAsync("Could not send the alert");

        Assert.Equal(3, webhook.Bodies.Count);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("secret-path"));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData(Webhook, true)]
    [InlineData("http://hooks.example/x", false)]
    [InlineData("hooks.example", false)]
    public void Webhook_must_be_https(string? url, bool valid) =>
        Assert.Equal(valid, new ModerationOptions { AlertWebhookUrl = url }.HasValidWebhook);

    private static PawMapFactory FactoryWith(FakeWebhook webhook, LogCollector? logs = null) => new(
        new() { ["Moderation:AlertWebhookUrl"] = Webhook, ["Moderation:AlertRetryDelay"] = "00:00:00.01" },
        services =>
        {
            services.AddHttpClient(ModerationAlerts.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => webhook);
            if (logs is not null) services.AddSingleton<ILoggerProvider>(logs);
        });

    // BUG-011
    [Theory]
    [InlineData("?kind=0")]
    [InlineData("?species=1")]
    [InlineData("?species=Dog,Cat")]
    public async Task List_rejects_numbers_and_combinations(string query)
    {
        await using var factory = new PawMapFactory();
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.CreateClient().GetAsync($"/found-pets{query}")).StatusCode);
    }

    [Fact]
    public async Task Reports_and_flags_reject_numbers_and_trim_the_comment_first()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/found-pets", Helpers.ReportForm(species: "1"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/found-pets", Helpers.ReportForm(kind: "0"))).StatusCode);
        var pet = await Helpers.SeedAsync(factory);
        Assert.Equal(HttpStatusCode.BadRequest, await FlagAsync(client, pet.Id, 1, reason: "0"));

        var padded = await client.PostAsync("/found-pets", Helpers.ReportForm(comment: $"  {new string('a', 500)}  "));
        Assert.Equal(HttpStatusCode.Created, padded.StatusCode);
    }

    // SEC-011
    [Fact]
    public async Task Rate_limits_count_one_ipv6_64_as_one_client()
    {
        await using var factory = new PawMapFactory(new() { ["RateLimits:ReadsPerMinute"] = "1" });
        var client = factory.CreateClient();
        async Task<HttpStatusCode> Get(string ip)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/found-pets");
            request.Headers.Add("X-Forwarded-For", ip);
            return (await client.SendAsync(request)).StatusCode;
        }
        Assert.Equal(HttpStatusCode.OK, await Get("2001:db8:1:2::1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Get("2001:db8:1:2:ffff::9"));
        Assert.Equal(HttpStatusCode.OK, await Get("2001:db8:1:3::1"));
    }

    // ARCH-003, UX-013
    [Fact]
    public async Task My_reports_come_in_pages_and_say_whether_they_are_listed()
    {
        await using var factory = new PawMapFactory(new() { ["FoundPetsList:MyReportsPageSize"] = "2" });
        var client = ClientFor(factory);
        var old = await Helpers.SeedAsync(factory, ownerDeviceId: Device, createdAt: DateTimeOffset.UtcNow.AddDays(-31));
        var hidden = await Helpers.SeedAsync(factory, ownerDeviceId: Device, hidden: true);
        var current = await Helpers.SeedAsync(factory, ownerDeviceId: Device);

        var first = await client.GetAsync("/my-reports");
        Assert.Equal("true", first.Headers.GetValues("X-Truncated").Single());
        var page = (await first.Content.ReadFromJsonAsync<JsonElement[]>())!;
        Assert.Equal([current.Id, hidden.Id], page.Select(p => p.GetProperty("id").GetInt32()));
        Assert.Equal([true, false], page.Select(p => p.GetProperty("listed").GetBoolean()));

        var second = await client.GetAsync($"/my-reports?before={hidden.Id}");
        Assert.Equal("false", second.Headers.GetValues("X-Truncated").Single());
        var last = Assert.Single((await second.Content.ReadFromJsonAsync<JsonElement[]>())!);
        Assert.Equal(old.Id, last.GetProperty("id").GetInt32());
        Assert.False(last.GetProperty("listed").GetBoolean());
    }

    // OPS-013
    [Fact]
    public async Task A_connection_lost_after_saving_does_not_duplicate_the_report_or_lose_its_photo()
    {
        var drop = new DropAfterCommit();
        await using var factory = new PawMapFactory(configure: services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(drop)));
        var client = ClientFor(factory);

        drop.Armed = true;
        var created = await client.PostAsync("/found-pets", Helpers.ReportForm());
        Assert.False(drop.Armed, "the connection should have been dropped");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Empty(factory.Photos.Deleted);
        await using (var db = factory.CreateDbContext()) Assert.Equal([id], db.FoundPets.Select(p => p.Id).ToArray());

        drop.Armed = true;
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/found-pets/{id}")).StatusCode);
        Assert.False(drop.Armed, "the connection should have been dropped");
        await using (var db = factory.CreateDbContext()) Assert.Empty(db.FoundPets);
    }

    [Fact]
    public async Task Readiness_checks_the_database_but_health_does_not()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);

        await using (var db = factory.CreateDbContext()) await db.Database.EnsureDeletedAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    /// <summary>Fails once, right after the database has committed, like a connection that drops then.</summary>
    private sealed class DropAfterCommit : DbTransactionInterceptor
    {
        public bool Armed { get; set; }

        public override Task TransactionCommittedAsync(
            DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (!Armed) return Task.CompletedTask;
            Armed = false;
            throw new NpgsqlException("Connection dropped", new IOException());
        }
    }

    /// <summary>Gives the listed answers in turn, then 200.</summary>
    private sealed class FakeWebhook(params HttpStatusCode[] answers) : HttpMessageHandler
    {
        private readonly ConcurrentQueue<HttpStatusCode> _answers = new(answers);
        public ConcurrentQueue<string> Bodies { get; } = [];
        public Exception? Error { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Enqueue(await request.Content!.ReadAsStringAsync(cancellationToken));
            if (Error is not null) throw Error;
            return new HttpResponseMessage(_answers.TryDequeue(out var answer) ? answer : HttpStatusCode.OK);
        }

        public Task WaitForAsync(int count) => Helpers.WaitUntilAsync(() => Bodies.Count >= count);
    }

    private sealed class LogCollector : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Lines { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format) =>
            Lines.Enqueue($"{format(state, error)} {error}");
        public Task WaitForAsync(string text) => Helpers.WaitUntilAsync(() => Lines.Any(l => l.Contains(text)));
        public void Dispose() { }
    }
}
