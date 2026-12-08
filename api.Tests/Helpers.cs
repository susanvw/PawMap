using System.Net.Http.Headers;

public static class Helpers
{
    public static MultipartFormDataContent ReportForm(
        string species = "Dog", double latitude = -33.9, double longitude = 18.4,
        string? comment = null, string contentType = "image/jpeg", int photoBytes = 100)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(species), "species" },
            { new StringContent(latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)), "latitude" },
            { new StringContent(longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)), "longitude" },
        };
        if (comment is not null) form.Add(new StringContent(comment), "comment");

        var photo = new ByteArrayContent(new byte[photoBytes]);
        photo.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(photo, "photo", "photo.jpg");
        return form;
    }

    /// <summary>Inserts a report straight into the database, bypassing the API and its rate limits.</summary>
    public static async Task<FoundPet> SeedAsync(
        PawMapFactory factory, double latitude = -33.9, double longitude = 18.4,
        DateTimeOffset? createdAt = null, bool hidden = false)
    {
        await using var db = factory.CreateDbContext();
        var pet = new FoundPet
        {
            Species = PetSpecies.Cat,
            PhotoUrl = "https://photos.example/seed.jpg",
            PhotoPublicId = "seed",
            Latitude = latitude,
            Longitude = longitude,
            Status = "Found",
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
            Hidden = hidden,
        };
        db.FoundPets.Add(pet);
        await db.SaveChangesAsync();
        return pet;
    }
}
