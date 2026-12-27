using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Starts the API against a fresh Postgres database for each test.
/// Set PAWMAP_TEST_DB to a connection string without a database name
/// (default: the docker-compose Postgres on localhost:5433).
/// </summary>
public sealed class PawMapFactory : WebApplicationFactory<Program>
{
    private readonly string _database = $"pawmap_test_{Guid.NewGuid():N}";
    private readonly Dictionary<string, string?> _settings;

    public FakePhotoStorage Photos { get; } = new();

    private readonly Action<IServiceCollection>? _configure;

    public PawMapFactory(Dictionary<string, string?>? settings = null, Action<IServiceCollection>? configure = null)
    {
        _settings = settings ?? [];
        _configure = configure;
    }

    private string ConnectionString =>
        $"{Environment.GetEnvironmentVariable("PAWMAP_TEST_DB") ?? "Host=localhost;Port=5433;Username=pawmap;Password=pawmap"};Database={_database}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("CLOUDINARY_URL", "");
        // Tests call the retention service themselves.
        builder.UseSetting("Retention:Enabled", "false");
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IPhotoStorage>(Photos);
            _configure?.Invoke(services);
        });
    }

    public AppDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);

    public override async ValueTask DisposeAsync()
    {
        await using (var db = CreateDbContext())
        {
            await db.Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
    }
}

public class FakePhotoStorage : IPhotoStorage
{
    public ConcurrentBag<string> Deleted { get; } = [];

    public ConcurrentBag<string> Saved { get; } = [];

    /// <summary>Set to make deletes fail, like a Cloudinary outage.</summary>
    public bool FailDeletes { get; set; }

    /// <summary>Runs during each save, to change things between the upload and the insert.</summary>
    public Func<Task>? OnSave { get; set; }

    public async Task<StoredPhoto> SaveAsync(IFormFile photo, string extension, CancellationToken cancellationToken)
    {
        if (OnSave is not null) await OnSave();
        var id = $"test/{Guid.NewGuid()}";
        Saved.Add(id);
        return new StoredPhoto($"https://photos.example/{id}{extension}", id);
    }

    public Task DeleteAsync(string url, string? publicId)
    {
        if (FailDeletes) throw new InvalidOperationException("Photo storage is down: secret-detail");
        Deleted.Add(publicId ?? url);
        return Task.CompletedTask;
    }
}
