using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

/// <summary>Spec 0007: flag and remove reports.</summary>
public class ModerationTests
{
    private const string Key = "test-admin-key";

    private static PawMapFactory Factory() => new(new() { ["ADMIN_API_KEY"] = Key });

    private static Task<HttpResponseMessage> FlagAsync(HttpClient client, int id, string device, string reason = "Spam", string ip = "203.0.113.1")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/found-pets/{id}/flags")
        {
            Content = JsonContent.Create(new { reason, deviceId = device }),
        };
        request.Headers.Add("X-Forwarded-For", ip);
        return client.SendAsync(request);
    }

    private static HttpClient Admin(PawMapFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(AdminEndpoints.KeyHeader, Key);
        return client;
    }

    [Fact]
    public async Task Flag_is_accepted_and_repeat_from_same_device_counts_once()
    {
        await using var factory = Factory();
        var client = factory.CreateClient();
        var pet = await Helpers.SeedAsync(factory);

        Assert.Equal(HttpStatusCode.NoContent, (await FlagAsync(client, pet.Id, "device-a")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await FlagAsync(client, pet.Id, "device-a", "Other")).StatusCode);

        await using var db = factory.CreateDbContext();
        Assert.Equal(1, db.ReportFlags.Count(f => f.FoundPetId == pet.Id));
    }

    [Fact]
    public async Task Invalid_flag_is_rejected()
    {
        await using var factory = Factory();
        var client = factory.CreateClient();
        var pet = await Helpers.SeedAsync(factory);

        Assert.Equal(HttpStatusCode.BadRequest, (await FlagAsync(client, pet.Id, "device-a", "Boring")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await FlagAsync(client, pet.Id, "")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await FlagAsync(client, 9999, "device-a")).StatusCode);
    }

    [Fact]
    public async Task Three_flags_hide_the_report_and_unhiding_resets_the_count()
    {
        await using var factory = Factory();
        var client = factory.CreateClient();
        var pet = await Helpers.SeedAsync(factory);

        await FlagAsync(client, pet.Id, "a", ip: "203.0.113.1");
        await FlagAsync(client, pet.Id, "b", ip: "203.0.113.2");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);
        await FlagAsync(client, pet.Id, "c", ip: "203.0.113.3");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);

        var admin = Admin(factory);
        var unhide = await admin.PatchAsJsonAsync($"/admin/found-pets/{pet.Id}", new { hidden = false });
        Assert.Equal(HttpStatusCode.OK, unhide.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);

        // One new flag after the review doesn't hide it again.
        await FlagAsync(client, pet.Id, "d", ip: "203.0.113.4");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);
    }

    [Fact]
    public async Task Admin_needs_the_right_key()
    {
        await using var factory = Factory();
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/admin/found-pets")).StatusCode);

        client.DefaultRequestHeaders.Add(AdminEndpoints.KeyHeader, "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/admin/found-pets")).StatusCode);
    }

    [Fact]
    public async Task Admin_is_disabled_without_a_key_configured()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(AdminEndpoints.KeyHeader, "anything");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/admin/found-pets")).StatusCode);
    }

    [Fact]
    public async Task Admin_lists_flagged_reports_with_their_flags()
    {
        await using var factory = Factory();
        var client = factory.CreateClient();
        var flagged = await Helpers.SeedAsync(factory);
        await Helpers.SeedAsync(factory);
        await FlagAsync(client, flagged.Id, "a", "Inappropriate");

        var results = (await Admin(factory).GetFromJsonAsync<JsonElement[]>("/admin/found-pets?flagged=true"))!;
        var item = Assert.Single(results);
        Assert.Equal(flagged.Id, item.GetProperty("id").GetInt32());
        Assert.Equal("Inappropriate", item.GetProperty("flags")[0].GetProperty("reason").GetString());

        var all = (await Admin(factory).GetFromJsonAsync<JsonElement[]>("/admin/found-pets"))!;
        Assert.Equal(2, all.Length);
    }

    [Fact]
    public async Task Admin_hides_and_deletes_reports_and_their_photos()
    {
        await using var factory = Factory();
        var client = factory.CreateClient();
        var admin = Admin(factory);
        var pet = await Helpers.SeedAsync(factory);
        await FlagAsync(client, pet.Id, "a");

        await admin.PatchAsJsonAsync($"/admin/found-pets/{pet.Id}", new { hidden = true });
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/found-pets/{pet.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/admin/found-pets/{pet.Id}")).StatusCode);
        Assert.Contains("seed", factory.Photos.Deleted);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/admin/found-pets/{pet.Id}")).StatusCode);

        await using var db = factory.CreateDbContext();
        Assert.Empty(db.ReportFlags);
    }
}
