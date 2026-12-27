using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

/// <summary>Spec 0017: blocking and hiding posters.</summary>
public class BlockingTests
{
    private const string Key = "test-admin-key";
    private const string Abuser = "abuser-device";

    private static HttpClient ClientFor(PawMapFactory factory, string deviceId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Device-Id", deviceId);
        return client;
    }

    private static HttpClient Admin(PawMapFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(AdminEndpoints.KeyHeader, Key);
        return client;
    }

    private static async Task<int[]> ListIdsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement[]>("/found-pets"))!.Select(p => p.GetProperty("id").GetInt32()).Order().ToArray();

    [Fact]
    public async Task Hiding_a_poster_hides_all_their_reports_for_that_viewer_only()
    {
        await using var factory = new PawMapFactory();
        var viewer = ClientFor(factory, "viewer");
        var first = await Helpers.SeedAsync(factory, ownerDeviceId: Abuser);
        var second = await Helpers.SeedAsync(factory, ownerDeviceId: Abuser);
        var other = await Helpers.SeedAsync(factory, ownerDeviceId: "other");
        var ownerless = await Helpers.SeedAsync(factory);

        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await viewer.PostAsync($"/found-pets/{first.Id}/hide-poster", null)).StatusCode);
        }
        Assert.Equal([other.Id, ownerless.Id], await ListIdsAsync(viewer));
        Assert.Equal(4, (await ListIdsAsync(factory.CreateClient())).Length);
        Assert.Equal(4, (await ListIdsAsync(ClientFor(factory, Abuser))).Length);

        // Later reports are hidden too.
        await Helpers.SeedAsync(factory, ownerDeviceId: Abuser);
        Assert.Equal([other.Id, ownerless.Id], await ListIdsAsync(viewer));

        Assert.Equal(HttpStatusCode.NoContent, (await viewer.DeleteAsync("/hidden-posters")).StatusCode);
        Assert.Contains(second.Id, await ListIdsAsync(viewer));
    }

    [Fact]
    public async Task Hiding_needs_a_device_id_and_someone_elses_report()
    {
        await using var factory = new PawMapFactory();
        var viewer = ClientFor(factory, "viewer");
        var own = await Helpers.SeedAsync(factory, ownerDeviceId: "viewer");
        var other = await Helpers.SeedAsync(factory, ownerDeviceId: "other");
        var ownerless = await Helpers.SeedAsync(factory);
        var hidden = await Helpers.SeedAsync(factory, ownerDeviceId: "other", hidden: true);

        async Task<HttpStatusCode> Hide(HttpClient client, int id) => (await client.PostAsync($"/found-pets/{id}/hide-poster", null)).StatusCode;
        Assert.Equal(HttpStatusCode.BadRequest, await Hide(factory.CreateClient(), other.Id));
        Assert.Equal(HttpStatusCode.BadRequest, await Hide(viewer, own.Id));
        Assert.Equal(HttpStatusCode.NotFound, await Hide(viewer, ownerless.Id));
        Assert.Equal(HttpStatusCode.NotFound, await Hide(viewer, hidden.Id));
        Assert.Equal(HttpStatusCode.NotFound, await Hide(viewer, 9999));
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.CreateClient().DeleteAsync("/hidden-posters")).StatusCode);
    }

    [Fact]
    public async Task Hiding_posters_is_rate_limited()
    {
        await using var factory = new PawMapFactory(new() { ["RateLimits:OwnerActionsPerHour"] = "1" });
        var viewer = ClientFor(factory, "viewer");
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.PostAsync("/found-pets/1/hide-poster", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await viewer.PostAsync("/found-pets/1/hide-poster/", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await viewer.DeleteAsync("/hidden-posters")).StatusCode);
    }

    [Fact]
    public async Task A_blocked_poster_cannot_post_until_unblocked()
    {
        await using var factory = new PawMapFactory(new() { ["ADMIN_API_KEY"] = Key });
        var admin = Admin(factory);
        var abuser = ClientFor(factory, Abuser);
        var pet = await Helpers.SeedAsync(factory, ownerDeviceId: Abuser);
        var second = await Helpers.SeedAsync(factory, ownerDeviceId: Abuser);
        var ownerless = await Helpers.SeedAsync(factory);

        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/admin/found-pets/{pet.Id}/block-poster", null)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/admin/found-pets/{ownerless.Id}/block-poster", null)).StatusCode);

        // Deleting the report keeps the block.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/admin/found-pets/{pet.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await abuser.PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);
        Assert.Empty(factory.Photos.Saved);
        Assert.Equal(HttpStatusCode.Created, (await ClientFor(factory, "other").PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);

        // The operator can find the poster's other reports.
        var all = (await admin.GetFromJsonAsync<JsonElement[]>("/admin/found-pets"))!;
        var remaining = Assert.Single(all, p => p.GetProperty("posterBlocked").GetBoolean());
        var poster = remaining.GetProperty("poster").GetString();
        var theirs = (await admin.GetFromJsonAsync<JsonElement[]>($"/admin/found-pets?poster={poster}"))!;
        Assert.Equal(second.Id, Assert.Single(theirs).GetProperty("id").GetInt32());

        var block = Assert.Single((await admin.GetFromJsonAsync<JsonElement[]>("/admin/blocked-posters"))!);
        Assert.Equal(poster, block.GetProperty("poster").GetString());
        var url = $"/admin/blocked-posters/{block.GetProperty("id").GetInt32()}";
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await abuser.PostAsync("/found-pets", Helpers.ReportForm())).StatusCode);
    }

    [Fact]
    public async Task Blocking_needs_the_admin_key()
    {
        await using var factory = new PawMapFactory(new() { ["ADMIN_API_KEY"] = Key });
        var client = factory.CreateClient();
        var pet = await Helpers.SeedAsync(factory, ownerDeviceId: Abuser);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync($"/admin/found-pets/{pet.Id}/block-poster", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/admin/blocked-posters")).StatusCode);
    }
}
