using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

/// <summary>Spec 0012 lost reports, 0013 owner actions, 0014 contact details.</summary>
public class ReuniteTests
{
    private const string Device = "device-aaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private static HttpClient ClientFor(PawMapFactory factory, string? deviceId = Device)
    {
        var client = factory.CreateClient();
        if (deviceId is not null) client.DefaultRequestHeaders.Add("X-Device-Id", deviceId);
        return client;
    }

    private static async Task<JsonElement> CreateAsync(HttpClient client, MultipartFormDataContent form)
    {
        var response = await client.PostAsync("/found-pets", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement[]> ListAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync($"/found-pets{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
    }

    [Fact]
    public async Task Lost_report_keeps_kind_and_pet_name()
    {
        await using var factory = new PawMapFactory();
        var pet = await CreateAsync(ClientFor(factory), Helpers.ReportForm(kind: "lost", petName: " Bella "));
        Assert.Equal("Lost", pet.GetProperty("kind").GetString());
        Assert.Equal("Bella", pet.GetProperty("petName").GetString());
        Assert.False(pet.TryGetProperty("ownerDeviceHash", out _), "the owner hash must not be public");
    }

    [Theory]
    [InlineData("Stolen", null, null, null, "kind")]
    [InlineData(null, "123456789012345678901234567890123456789012345678901", null, null, "petName")]
    [InlineData(null, null, "12345", null, "contactPhone")]
    [InlineData(null, null, "082 555 1234 ext", null, "contactPhone")]
    [InlineData(null, null, null, "not-an-email", "contactEmail")]
    public async Task Invalid_new_fields_are_rejected(string? kind, string? petName, string? phone, string? email, string field)
    {
        await using var factory = new PawMapFactory();
        var response = await ClientFor(factory).PostAsync("/found-pets",
            Helpers.ReportForm(kind: kind, petName: petName, contactPhone: phone, contactEmail: email));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task List_filters_by_kind_and_species()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient();
        await Helpers.SeedAsync(factory, kind: ReportKind.Lost, species: PetSpecies.Dog);
        await Helpers.SeedAsync(factory, kind: ReportKind.Found, species: PetSpecies.Dog);
        await Helpers.SeedAsync(factory, kind: ReportKind.Found, species: PetSpecies.Cat);

        Assert.Equal(3, (await ListAsync(client)).Length);
        Assert.Single(await ListAsync(client, "?kind=Lost"));
        Assert.Equal(2, (await ListAsync(client, "?species=dog")).Length);
        Assert.Single(await ListAsync(client, "?kind=Found&species=Cat"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/found-pets?kind=Stolen")).StatusCode);
    }

    [Fact]
    public async Task Lost_reports_stay_listed_longer_than_found_reports()
    {
        await using var factory = new PawMapFactory();
        var client = factory.CreateClient(); // starts the API, which migrates the database
        var fortyDaysAgo = DateTimeOffset.UtcNow.AddDays(-40);
        var lost = await Helpers.SeedAsync(factory, createdAt: fortyDaysAgo, kind: ReportKind.Lost);
        await Helpers.SeedAsync(factory, createdAt: fortyDaysAgo, kind: ReportKind.Found);

        var listed = await ListAsync(client);
        Assert.Equal(lost.Id, Assert.Single(listed).GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Contact_details_are_public_only_when_set()
    {
        await using var factory = new PawMapFactory();
        var client = ClientFor(factory);
        var with = await CreateAsync(client, Helpers.ReportForm(contactPhone: "+27 82 555-1234", contactEmail: "finder@example.com"));
        var without = await CreateAsync(client, Helpers.ReportForm());

        Assert.Equal("+27 82 555-1234", with.GetProperty("contactPhone").GetString());
        Assert.Equal("finder@example.com", with.GetProperty("contactEmail").GetString());
        Assert.False(without.TryGetProperty("contactPhone", out _));
        Assert.False(without.TryGetProperty("contactEmail", out _));
    }

    [Fact]
    public async Task Owner_sees_own_reports_only()
    {
        await using var factory = new PawMapFactory();
        await CreateAsync(ClientFor(factory), Helpers.ReportForm());
        await CreateAsync(ClientFor(factory, "someone-else"), Helpers.ReportForm());
        await Helpers.SeedAsync(factory); // an older report with no owner

        var mine = await ClientFor(factory).GetFromJsonAsync<JsonElement[]>("/my-reports");
        Assert.Single(mine!);
        Assert.Equal(HttpStatusCode.BadRequest, (await ClientFor(factory, null).GetAsync("/my-reports")).StatusCode);
    }

    [Fact]
    public async Task Owner_can_mark_reunited_which_hides_it_and_its_contact()
    {
        await using var factory = new PawMapFactory();
        var client = ClientFor(factory);
        var pet = await CreateAsync(client, Helpers.ReportForm(contactEmail: "finder@example.com"));
        var id = pet.GetProperty("id").GetInt32();

        var response = await client.PatchAsJsonAsync($"/found-pets/{id}", new { status = "Reunited" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Empty(await ListAsync(client));
        var single = await client.GetFromJsonAsync<JsonElement>($"/found-pets/{id}");
        Assert.Equal("Reunited", single.GetProperty("status").GetString());
        Assert.False(single.TryGetProperty("contactEmail", out _));

        var mine = await client.GetFromJsonAsync<JsonElement[]>("/my-reports");
        Assert.Equal("Reunited", Assert.Single(mine!).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Other_devices_and_ownerless_reports_get_404()
    {
        await using var factory = new PawMapFactory();
        var pet = await CreateAsync(ClientFor(factory), Helpers.ReportForm());
        var id = pet.GetProperty("id").GetInt32();
        var old = await Helpers.SeedAsync(factory);

        var stranger = ClientFor(factory, "someone-else");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PatchAsJsonAsync($"/found-pets/{id}", new { status = "Reunited" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/found-pets/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(factory, null).DeleteAsync($"/found-pets/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(factory).DeleteAsync($"/found-pets/{old.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(factory).DeleteAsync("/found-pets/999999")).StatusCode);
        Assert.Equal(2, (await ListAsync(stranger)).Length);
    }

    [Fact]
    public async Task Only_reunited_is_an_allowed_status()
    {
        await using var factory = new PawMapFactory();
        var client = ClientFor(factory);
        var id = (await CreateAsync(client, Helpers.ReportForm())).GetProperty("id").GetInt32();
        var response = await client.PatchAsJsonAsync($"/found-pets/{id}", new { status = "Open" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Owner_can_delete_report_and_photo()
    {
        await using var factory = new PawMapFactory();
        var client = ClientFor(factory);
        var id = (await CreateAsync(client, Helpers.ReportForm())).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/found-pets/{id}")).StatusCode);
        Assert.Single(factory.Photos.Deleted);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/found-pets/{id}")).StatusCode);
    }
}
