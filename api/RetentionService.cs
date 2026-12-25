using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

/// <summary>
/// Deletes reports a set time after they leave the map (spec 0015). Runs at startup and then daily;
/// the free Render instance sleeps, so waking up is often what triggers it.
/// </summary>
public class RetentionService(
    IServiceScopeFactory scopes, IOptions<RetentionOptions> retention, IOptions<ListOptions> listing,
    ILogger<RetentionService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!retention.Value.Enabled) return;

        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        do
        {
            try
            {
                await DeleteExpiredAsync(stoppingToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogError(error, "Deleting expired reports failed; trying again tomorrow");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Deletes every expired report and returns how many were deleted.</summary>
    public async Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var foundBefore = now.AddDays(-listing.Value.DefaultDays - retention.Value.DaysAfterListing);
        var lostBefore = now.AddDays(-listing.Value.LostDefaultDays - retention.Value.DaysAfterListing);

        List<int> ids;
        await using (var scope = scopes.CreateAsyncScope())
        {
            ids = await scope.ServiceProvider.GetRequiredService<AppDbContext>().FoundPets
                .Where(p => p.Kind == ReportKind.Lost ? p.CreatedAt < lostBefore : p.CreatedAt < foundBefore)
                .OrderBy(p => p.CreatedAt)
                .Select(p => p.Id)
                .ToListAsync(cancellationToken);
        }

        var deleted = 0;
        foreach (var id in ids)
        {
            // A fresh context per report, so one failure doesn't affect the rest.
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            try
            {
                if (await db.FoundPets.FindAsync([id], cancellationToken) is not { } report) continue;
                await ReportRemoval.DeleteAsync(
                    db, scope.ServiceProvider.GetRequiredService<IPhotoStorage>(), report, cancellationToken);
                deleted++;
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogError(error, "Could not delete expired report {ReportId}", id);
            }
        }

        if (deleted > 0) logger.LogInformation("Deleted {Count} expired reports", deleted);
        return deleted;
    }
}
