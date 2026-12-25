using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

/// <summary>Spec 0015: fixes for the 2026-12-16 audit findings.</summary>
public class AuditRemediationTests
{
    private const string Device = "device-aaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private static HttpClient ClientFor(PawMapFactory factory, string deviceId = Device)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Device-Id", deviceId);
        return client;
    }

    private static async Task<HttpResponseMessage> FlagAsync(HttpClient client, int id, string device, string ip)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/found-pets/{id}/flags")
        {
            Content = JsonContent.Create(new { reason = "Spam", deviceId = device }),
        };
        request.Headers.Add("X-Forwarded-For", ip);
        return await client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, string key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/found-pets") { Content = Helpers.ReportForm() };
        request.Headers.Add("Idempotency-Key", key);
        return client.SendAsync(request);
    }

    // SEC-001
    [Fact]
    public async Task Flags_store_only_hashes()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        var pet = await Helpers.SeedAsync(factory);
        Assert.Equal(HttpStatusCode.NoContent, (await FlagAsync(client, pet.Id, Device, "203.0.113.9")).StatusCode);

        await using var db = factory.CreateDbContext();
        var flag = Assert.Single(db.ReportFlags);
        Assert.Equal(FoundPetEndpoints.HashDeviceId(Device), flag.DeviceHash);
        Assert.NotNull(flag.NetworkHash);
        Assert.DoesNotContain("203.0.113", flag.NetworkHash);
    }

    // SEC-001: ids stored before the fix are hashed, and still count as the same device.
    [Fact]
    public async Task Migration_hashes_existing_raw_device_ids()
    {
        await using var factory = new PawMapFactory();
        await using (var db = factory.CreateDbContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261214061245_AddLostReportsOwnersAndContact");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "FoundPets" ("Kind","Species","PhotoUrl","Latitude","Longitude","Status","CreatedAt","Hidden")
                VALUES ('Found','Dog','https://photos.example/x.jpg',1,1,'Open',now(),false);
                """);
            await db.Database.ExecuteSqlRawAsync($"""
                INSERT INTO "ReportFlags" ("FoundPetId","Reason","DeviceId","CreatedAt")
                SELECT "Id",'Spam','{Device}',now() FROM "FoundPets";
                """);
        }

        var client = factory.CreateClient(); // Starts the API, which applies the remaining migration.
        await using var after = factory.CreateDbContext();
        var flag = Assert.Single(after.ReportFlags.AsNoTracking());
        Assert.Equal(FoundPetEndpoints.HashDeviceId(Device), flag.DeviceHash);

        await FlagAsync(client, flag.FoundPetId, Device, "203.0.113.9");
        Assert.Equal(1, await after.ReportFlags.CountAsync());
    }

    // SEC-002
    [Fact]
    public async Task One_network_cannot_hide_a_report()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        var pet = await Helpers.SeedAsync(factory);

        for (var i = 0; i < 6; i++) await FlagAsync(client, pet.Id, $"made-up-{i}", "203.0.113.1");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);

        await FlagAsync(client, pet.Id, "b", "203.0.113.2");
        await FlagAsync(client, pet.Id, "c", "203.0.113.3");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);
    }

    [Fact]
    public void Ipv6_addresses_in_one_64_are_one_network()
    {
        var hasher = new NetworkHasher(new ConfigurationBuilder().Build());
        Assert.Equal(hasher.Hash(IPAddress.Parse("2001:db8:1:2::1")), hasher.Hash(IPAddress.Parse("2001:db8:1:2:ffff::9")));
        Assert.NotEqual(hasher.Hash(IPAddress.Parse("2001:db8:1:2::1")), hasher.Hash(IPAddress.Parse("2001:db8:1:3::1")));
        Assert.Equal(hasher.Hash(IPAddress.Parse("::ffff:203.0.113.1")), hasher.Hash(IPAddress.Parse("203.0.113.1")));
    }

    // SEC-003
    [Fact]
    public async Task Contact_details_are_private_once_a_report_leaves_the_map()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        var old = await Helpers.SeedAsync(factory, createdAt: DateTimeOffset.UtcNow.AddDays(-31), contactPhone: "0215550100", ownerDeviceId: Device);
        var current = await Helpers.SeedAsync(factory, contactPhone: "0215550100");

        var expired = await client.GetFromJsonAsync<JsonElement>($"/found-pets/{old.Id}");
        Assert.False(expired.TryGetProperty("contactPhone", out _));
        var listed = (await client.GetFromJsonAsync<JsonElement[]>("/found-pets?since=2020-01-01T00:00:00Z"))!;
        Assert.False(listed.Single(p => p.GetProperty("id").GetInt32() == old.Id).TryGetProperty("contactPhone", out _));
        Assert.True((await client.GetFromJsonAsync<JsonElement>($"/found-pets/{current.Id}")).TryGetProperty("contactPhone", out _));

        // The poster still sees their own.
        var mine = (await ClientFor(factory).GetFromJsonAsync<JsonElement[]>("/my-reports"))!;
        Assert.True(Assert.Single(mine).TryGetProperty("contactPhone", out _));
    }

    // SEC-003: retention
    [Fact]
    public async Task Retention_deletes_reports_90_days_after_they_leave_the_map()
    {
        await using var factory = new PawMapFactory();
        factory.CreateClient();
        DateTimeOffset Ago(int days) => DateTimeOffset.UtcNow.AddDays(-days);
        await Helpers.SeedAsync(factory, createdAt: Ago(121));
        await Helpers.SeedAsync(factory, createdAt: Ago(151), kind: ReportKind.Lost, hidden: true);
        var keptFound = await Helpers.SeedAsync(factory, createdAt: Ago(119));
        var keptLost = await Helpers.SeedAsync(factory, createdAt: Ago(149), kind: ReportKind.Lost);

        var service = factory.Services.GetServices<IHostedService>().OfType<RetentionService>().Single();
        factory.Photos.FailDeletes = true;
        Assert.Equal(0, await service.DeleteExpiredAsync(CancellationToken.None));
        factory.Photos.FailDeletes = false;
        Assert.Equal(2, await service.DeleteExpiredAsync(CancellationToken.None));

        Assert.Equal(2, factory.Photos.Deleted.Count);
        await using var db = factory.CreateDbContext();
        Assert.Equal([keptFound.Id, keptLost.Id], db.FoundPets.OrderBy(p => p.Id).Select(p => p.Id).ToArray());
    }

    // SEC-007
    [Fact]
    public async Task Photo_type_is_checked_by_content()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        var html = await client.PostAsync("/found-pets", Helpers.ReportForm(photoHeader: "<html><script>"u8.ToArray()));
        Assert.Equal(HttpStatusCode.BadRequest, html.StatusCode);
        var tiny = await client.PostAsync("/found-pets", Helpers.ReportForm(photoBytes: 1));
        Assert.Equal(HttpStatusCode.BadRequest, tiny.StatusCode);

        // The app labels every photo image/jpeg; a PNG is stored as what it is.
        var png = await client.PostAsync("/found-pets", Helpers.ReportForm(photoHeader: [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]));
        Assert.Equal(HttpStatusCode.Created, png.StatusCode);
        Assert.EndsWith(".png", (await png.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("photoUrl").GetString());
        Assert.Single(factory.Photos.Saved);
    }

    [Theory]
    [InlineData("RIFF0000WEBP", ".webp")]
    [InlineData("0000ftypheic", ".heic")]
    [InlineData("0000ftypmp42", null)]
    [InlineData("RIFF0000WAVE", null)]
    public void Detects_webp_and_heic(string head, string? expected) =>
        Assert.Equal(expected, FoundPetValidation.DetectExtension(new MemoryStream(System.Text.Encoding.ASCII.GetBytes(head))));

    // SEC-010, SEC-005
    [Fact]
    public async Task Admin_key_guesses_are_limited()
    {
        await using var factory = new PawMapFactory(new() { ["ADMIN_API_KEY"] = "key", ["RateLimits:AdminPerMinute"] = "2" });
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/admin/found-pets")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/admin/found-pets")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/admin/found-pets")).StatusCode);
    }

    [Fact]
    public async Task Client_ip_can_come_from_the_header_cloudflare_sets()
    {
        await using var factory = new PawMapFactory(new()
        {
            ["ForwardedHeaders:ClientIpHeader"] = "CF-Connecting-IP",
            ["RateLimits:ReadsPerMinute"] = "1",
        });
        async Task<HttpStatusCode> Get(string ip, string forged)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/found-pets");
            request.Headers.Add("CF-Connecting-IP", ip);
            request.Headers.Add("X-Forwarded-For", forged);
            return (await factory.CreateClient().SendAsync(request)).StatusCode;
        }
        Assert.Equal(HttpStatusCode.OK, await Get("203.0.113.1", "198.51.100.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Get("203.0.113.1", "198.51.100.2"));
        Assert.Equal(HttpStatusCode.OK, await Get("203.0.113.2", "198.51.100.1"));
    }

    // BUG-002
    [Fact]
    public async Task Poster_sees_and_can_delete_a_hidden_report()
    {
        await using var factory = new PawMapFactory();
        var client = ClientFor(factory);
        var hidden = await Helpers.SeedAsync(factory, hidden: true, ownerDeviceId: Device);

        var mine = (await client.GetFromJsonAsync<JsonElement[]>("/my-reports"))!;
        Assert.True(Assert.Single(mine).GetProperty("hidden").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(factory, "other").DeleteAsync($"/found-pets/{hidden.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/found-pets/{hidden.Id}")).StatusCode);
        Assert.Single(factory.Photos.Deleted);
    }

    // BUG-003
    [Fact]
    public async Task Since_accepts_any_utc_offset()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        await Helpers.SeedAsync(factory, createdAt: DateTimeOffset.UtcNow.AddHours(-3));
        var since = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(2));

        async Task<int> Count(DateTimeOffset from) =>
            (await client.GetFromJsonAsync<JsonElement[]>($"/found-pets?since={Uri.EscapeDataString(from.ToString("O"))}"))!.Length;
        Assert.Equal(1, await Count(since.AddHours(-4)));
        Assert.Equal(0, await Count(since.AddHours(-2)));
    }

    // BUG-004
    [Fact]
    public async Task Phone_longer_than_the_column_is_rejected_not_a_500()
    {
        await using var factory = new PawMapFactory();
        var response = await factory.CreateClient().PostAsync("/found-pets",
            Helpers.ReportForm(contactPhone: "+27 (0) 21 - 555 - 01 00 - - - - 1"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(factory.Photos.Saved);
    }

    // BUG-005
    [Fact]
    public async Task Resending_a_report_does_not_duplicate_it()
    {
        await using var factory = new PawMapFactory();
        var client = ClientFor(factory);
        async Task<int> Id(HttpResponseMessage r)
        {
            Assert.Equal(HttpStatusCode.Created, r.StatusCode);
            return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        }

        var first = await Id(await SubmitAsync(client, "key-1"));
        Assert.Equal(first, await Id(await SubmitAsync(client, "key-1")));
        Assert.Single(factory.Photos.Saved);

        // Another report, and another device using the same key, are separate.
        Assert.NotEqual(first, await Id(await SubmitAsync(client, "key-2")));
        Assert.NotEqual(first, await Id(await SubmitAsync(ClientFor(factory, "other"), "key-1")));
        Assert.Equal(HttpStatusCode.BadRequest, (await SubmitAsync(client, new string('k', 65))).StatusCode);
    }

    [Fact]
    public async Task Simultaneous_resends_save_one_report_and_one_photo()
    {
        await using var factory = new PawMapFactory();
        var client = ClientFor(factory);
        // Hold both uploads until both have passed the "already saved?" check.
        var arrived = 0;
        var both = new TaskCompletionSource();
        factory.Photos.OnSave = () =>
        {
            if (Interlocked.Increment(ref arrived) == 2) both.SetResult();
            return both.Task.WaitAsync(TimeSpan.FromSeconds(20));
        };

        var responses = await Task.WhenAll(SubmitAsync(client, "same"), SubmitAsync(client, "same"));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.FoundPets.CountAsync());
        Assert.Equal(2, factory.Photos.Saved.Count);
        Assert.Single(factory.Photos.Deleted);
    }

    // BUG-006
    [Fact]
    public async Task Box_can_cross_the_180_meridian()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        await Helpers.SeedAsync(factory, -17, 175);
        await Helpers.SeedAsync(factory, -17, -175);
        await Helpers.SeedAsync(factory, -17, 0);

        Assert.Equal(2, (await client.GetFromJsonAsync<JsonElement[]>("/found-pets?minLat=-20&minLng=170&maxLat=-10&maxLng=-170"))!.Length);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/found-pets?minLat=NaN&minLng=1&maxLat=2&maxLng=3")).StatusCode);
    }

    // DATA-001, OPS-003
    [Fact]
    public async Task Failed_insert_removes_the_photo_and_returns_a_clean_problem()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        factory.Photos.OnSave = async () =>
        {
            await using var db = factory.CreateDbContext();
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"FoundPets\" RENAME TO \"Broken\"");
        };

        var response = await client.PostAsync("/found-pets", Helpers.ReportForm());
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("traceId", body);
        Assert.DoesNotContain("FoundPets", body);
        Assert.Equal(factory.Photos.Saved, factory.Photos.Deleted);
    }

    [Fact]
    public async Task Failed_photo_delete_keeps_the_report_so_it_can_be_retried()
    {
        await using var factory = new PawMapFactory();
        var client = ClientFor(factory);
        var pet = await Helpers.SeedAsync(factory, ownerDeviceId: Device);

        factory.Photos.FailDeletes = true;
        var failed = await client.DeleteAsync($"/found-pets/{pet.Id}");
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.DoesNotContain("secret-detail", await failed.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);

        factory.Photos.FailDeletes = false;
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/found-pets/{pet.Id}")).StatusCode);
    }

    // DATA-002
    [Theory]
    [InlineData("UPDATE \"FoundPets\" SET \"Status\" = 'Found'")]
    [InlineData("UPDATE \"FoundPets\" SET \"Kind\" = 'Stolen'")]
    [InlineData("UPDATE \"FoundPets\" SET \"Species\" = 'Parrot'")]
    public async Task Database_rejects_unknown_values(string sql)
    {
        await using var factory = new PawMapFactory();
        factory.CreateClient();
        await Helpers.SeedAsync(factory);
        await using var db = factory.CreateDbContext();
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));
    }

    // OPS-002
    [Fact]
    public void Production_needs_its_settings()
    {
        static void Check(string environment, Dictionary<string, string?> settings) => StartupChecks.Validate(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            new HostingEnvironment { EnvironmentName = environment });

        var error = Assert.Throws<InvalidOperationException>(() => Check("Production", new() { ["CLOUDINARY_URL"] = "" }));
        Assert.Contains("CLOUDINARY_URL", error.Message);
        Assert.Contains("NETWORK_HASH_KEY", error.Message);
        Check("Production", new() { ["CLOUDINARY_URL"] = "x", ["NETWORK_HASH_KEY"] = "y" });
        Check("Development", []);
    }

    // TEST-001: limits that had no test
    [Fact]
    public async Task Flags_and_owner_actions_are_limited()
    {
        await using var factory = new PawMapFactory(new() { ["RateLimits:FlagsPerHour"] = "1", ["RateLimits:OwnerActionsPerHour"] = "1" });
        var client = ClientFor(factory);
        var pet = await Helpers.SeedAsync(factory);
        Assert.Equal(HttpStatusCode.NoContent, (await FlagAsync(client, pet.Id, "a", "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await FlagAsync(client, pet.Id, "b", "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/found-pets/999")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.DeleteAsync("/found-pets/999")).StatusCode);
    }
}
