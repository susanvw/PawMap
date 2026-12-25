/// <summary>Stops a production deploy that is missing required settings (spec 0015).</summary>
public static class StartupChecks
{
    public static void Validate(IConfiguration configuration, IHostEnvironment environment)
    {
        if (!environment.IsProduction()) return;

        // Without these, photos would go to a disk that is wiped on every deploy, and network
        // hashes would use the public development key.
        string[] required = ["CLOUDINARY_URL", NetworkHasher.KeySetting];
        var missing = required.Where(name => string.IsNullOrWhiteSpace(configuration[name])).ToArray();
        if (missing.Length > 0)
        {
            throw new InvalidOperationException($"Missing required production settings: {string.Join(", ", missing)}.");
        }
    }
}
