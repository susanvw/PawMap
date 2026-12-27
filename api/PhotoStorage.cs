using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

public record StoredPhoto(string Url, string? PublicId);

public interface IPhotoStorage
{
    /// <summary>Stores the photo and returns the URL it can be loaded from.</summary>
    Task<StoredPhoto> SaveAsync(IFormFile photo, string extension, CancellationToken cancellationToken);

    /// <summary>Deletes a stored photo. Missing photos are ignored.</summary>
    Task DeleteAsync(string url, string? publicId);
}

/// <summary>
/// Saves photos to wwwroot/photos and returns a relative URL. For local
/// development only: on Render the disk is wiped on every deploy.
/// </summary>
public class LocalPhotoStorage : IPhotoStorage
{
    private static readonly string PhotosDirectory =
        Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "photos");

    public async Task<StoredPhoto> SaveAsync(IFormFile photo, string extension, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(PhotosDirectory);

        var fileName = $"{Guid.NewGuid()}{extension}";
        var filePath = Path.Combine(PhotosDirectory, fileName);

        await using var stream = File.Create(filePath);
        await photo.CopyToAsync(stream, cancellationToken);

        return new StoredPhoto($"/photos/{fileName}", null);
    }

    public Task DeleteAsync(string url, string? publicId)
    {
        const string prefix = "/photos/";
        if (url.StartsWith(prefix))
        {
            // Path.GetFileName drops any directory parts, so this can't leave the photos folder.
            var filePath = Path.Combine(PhotosDirectory, Path.GetFileName(url[prefix.Length..]));
            if (File.Exists(filePath)) File.Delete(filePath);
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// Uploads photos to Cloudinary and returns an absolute HTTPS URL.
/// Used whenever CLOUDINARY_URL is set.
/// </summary>
public class CloudinaryPhotoStorage(string cloudinaryUrl) : IPhotoStorage
{
    private const string Folder = "pawmap/found-pets";
    private readonly Cloudinary _cloudinary = new(cloudinaryUrl) { Api = { Secure = true } };

    public async Task<StoredPhoto> SaveAsync(IFormFile photo, string extension, CancellationToken cancellationToken)
    {
        await using var stream = photo.OpenReadStream();
        var result = await _cloudinary.UploadAsync(new ImageUploadParams
        {
            File = new FileDescription($"{Guid.NewGuid()}{extension}", stream),
            Folder = Folder,
            // Turn the photo upright and store the result. Transforming on upload also drops the
            // metadata, so a phone's GPS position never reaches the public photo (spec 0015).
            Transformation = new Transformation().Angle("exif"),
            // iPhones can send HEIC, which some Android phones can't show (spec 0016).
            Format = "jpg",
        }, cancellationToken);

        if (result.Error is not null)
        {
            throw new InvalidOperationException($"Cloudinary upload failed: {result.Error.Message}");
        }

        return new StoredPhoto(result.SecureUrl.ToString(), result.PublicId);
    }

    public async Task DeleteAsync(string url, string? publicId)
    {
        // Reports from before spec 0007 have no stored public id; derive it from the URL.
        publicId ??= PublicIdFromUrl(url);
        if (publicId is null) return;

        var result = await _cloudinary.DestroyAsync(new DeletionParams(publicId) { Invalidate = true }); // Also clears CDN copies.
        if (result.Error is not null)
        {
            throw new InvalidOperationException($"Cloudinary delete failed: {result.Error.Message}");
        }
    }

    // https://res.cloudinary.com/<cloud>/image/upload/v123/pawmap/found-pets/<guid>.jpg -> pawmap/found-pets/<guid>
    private static string? PublicIdFromUrl(string url)
    {
        var index = url.IndexOf(Folder + "/", StringComparison.Ordinal);
        if (index < 0) return null;
        var path = url[index..];
        var dot = path.LastIndexOf('.');
        return dot > 0 ? path[..dot] : path;
    }
}
