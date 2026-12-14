using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

/// <summary>Spec 0001: report a found pet. Spec 0009: the reports list.</summary>
public class FoundPetTests
{
    private static async Task<JsonElement[]> ListAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync($"/found-pets{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
    }

    [Fact]
    public async Task Health_is_ok()
    {
        await using var factory = new PawMapFactory();
        var response = await factory.CreateClient().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Created_report_is_listed_and_fetchable()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();

        var created = await client.PostAsync("/found-pets", Helpers.ReportForm(comment: "  Friendly  "));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var pet = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Dog", pet.GetProperty("species").GetString());
        Assert.Equal("Friendly", pet.GetProperty("comment").GetString());
        Assert.Equal("Open", pet.GetProperty("status").GetString());
        Assert.Equal("Found", pet.GetProperty("kind").GetString());
        Assert.False(pet.TryGetProperty("hidden", out _), "internal fields must not be public");

        var id = pet.GetProperty("id").GetInt32();
        Assert.Single(await ListAsync(client));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/found-pets/{id}")).StatusCode);
    }

    [Theory]
    [InlineData("Parrot", -33.9, 18.4, "image/jpeg", "species")]
    [InlineData("Dog", 91, 18.4, "image/jpeg", "latitude")]
    [InlineData("Dog", -33.9, 181, "image/jpeg", "longitude")]
    [InlineData("Dog", -33.9, 18.4, "text/html", "photo")]
    public async Task Invalid_report_is_rejected(string species, double lat, double lng, string type, string field)
    {
        await using var factory = new PawMapFactory();
        var response = await factory.CreateClient().PostAsync("/found-pets", Helpers.ReportForm(species, lat, lng, contentType: type));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Comment_over_500_characters_is_rejected()
    {
        await using var factory = new PawMapFactory();
        var response = await factory.CreateClient().PostAsync("/found-pets", Helpers.ReportForm(comment: new string('a', 501)));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Upload_over_the_server_size_cap_is_rejected()
    {
        await using var factory = new PawMapFactory();
        var response = await factory.CreateClient().PostAsync("/found-pets", Helpers.ReportForm(photoBytes: 12 * 1024 * 1024));
        Assert.True(response.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.BadRequest,
            $"expected 413 or 400, got {(int)response.StatusCode}");
        Assert.Empty(await ListAsync(factory.CreateClient()));
    }

    [Fact]
    public async Task Box_returns_only_reports_inside_it()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        var inside = await Helpers.SeedAsync(factory, -33.9, 18.4);
        await Helpers.SeedAsync(factory, 51.5, -0.1);

        var results = await ListAsync(client, "?minLat=-34&minLng=18&maxLat=-33&maxLng=19");
        Assert.Equal(inside.Id, Assert.Single(results).GetProperty("id").GetInt32());
    }

    [Theory]
    [InlineData("?minLat=-34&minLng=18")]
    [InlineData("?minLat=-33&minLng=18&maxLat=-34&maxLng=19")]
    [InlineData("?minLat=-95&minLng=18&maxLat=-33&maxLng=19")]
    public async Task Invalid_box_is_rejected(string query)
    {
        await using var factory = new PawMapFactory();
        var response = await factory.CreateClient().GetAsync($"/found-pets{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Only_last_30_days_by_default_and_since_overrides()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        await Helpers.SeedAsync(factory, createdAt: DateTimeOffset.UtcNow.AddDays(-31));
        await Helpers.SeedAsync(factory);

        Assert.Single(await ListAsync(client));
        var since = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-60).ToString("O"));
        Assert.Equal(2, (await ListAsync(client, $"?since={since}")).Length);
    }

    [Fact]
    public async Task List_is_capped_newest_first_and_flags_truncation()
    {
        await using var factory = new PawMapFactory(new() { ["FoundPetsList:MaxResults"] = "2" });
        var client = factory.CreateClient();
        for (var i = 3; i >= 1; i--)
        {
            await Helpers.SeedAsync(factory, createdAt: DateTimeOffset.UtcNow.AddMinutes(-i));
        }

        var response = await client.GetAsync("/found-pets");
        Assert.Equal("true", response.Headers.GetValues("X-Truncated").Single());
        var results = (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
        Assert.Equal(2, results.Length);
        Assert.True(results[0].GetProperty("createdAt").GetDateTimeOffset() > results[1].GetProperty("createdAt").GetDateTimeOffset());

        var small = await client.GetAsync("/found-pets?minLat=-90&minLng=-180&maxLat=90&maxLng=180");
        Assert.Equal("true", small.Headers.GetValues("X-Truncated").Single());
    }

    [Fact]
    public async Task Hidden_reports_are_not_public()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        var hidden = await Helpers.SeedAsync(factory, hidden: true);

        Assert.Empty(await ListAsync(client));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/found-pets/{hidden.Id}")).StatusCode);
    }
}
