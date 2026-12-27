using System.Net.Http.Headers;

public static class Helpers
{
    public static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0];

    public static MultipartFormDataContent ReportForm(
        string species = "Dog", double latitude = -33.9, double longitude = 18.4,
        string? comment = null, string contentType = "image/jpeg", int photoBytes = 100,
        string? kind = null, string? petName = null, string? contactPhone = null, string? contactEmail = null,
        byte[]? photoHeader = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(species), "species" },
            { new StringContent(latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)), "latitude" },
            { new StringContent(longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)), "longitude" },
        };
        if (comment is not null) form.Add(new StringContent(comment), "comment");
        if (kind is not null) form.Add(new StringContent(kind), "kind");
        if (petName is not null) form.Add(new StringContent(petName), "petName");
        if (contactPhone is not null) form.Add(new StringContent(contactPhone), "contactPhone");
        if (contactEmail is not null) form.Add(new StringContent(contactEmail), "contactEmail");

        var photo = new ByteArrayContent([.. photoHeader ?? JpegHeader, .. new byte[photoBytes]]);
        photo.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(photo, "photo", "photo.jpg");
        return form;
    }

    public static async Task WaitUntilAsync(Func<bool> done)
    {
        for (var i = 0; i < 200; i++)
        {
            if (done()) return;
            await Task.Delay(50);
        }
        Assert.Fail("Timed out waiting.");
    }

    /// <summary>Inserts a report straight into the database, bypassing the API and its rate limits.</summary>
    public static async Task<FoundPet> SeedAsync(
        PawMapFactory factory, double latitude = -33.9, double longitude = 18.4,
        DateTimeOffset? createdAt = null, bool hidden = false,
        ReportKind kind = ReportKind.Found, PetSpecies species = PetSpecies.Cat, string status = ReportStatus.Open,
        string? ownerDeviceId = null, string? contactPhone = null)
    {
        await using var db = factory.CreateDbContext();
        var pet = new FoundPet
        {
            Kind = kind,
            Species = species,
            PhotoUrl = "https://photos.example/seed.jpg",
            PhotoPublicId = "seed",
            Latitude = latitude,
            Longitude = longitude,
            Status = status,
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
            Hidden = hidden,
            OwnerDeviceHash = FoundPetEndpoints.HashDeviceId(ownerDeviceId),
            ContactPhone = contactPhone,
        };
        db.FoundPets.Add(pet);
        await db.SaveChangesAsync();
        return pet;
    }
}
