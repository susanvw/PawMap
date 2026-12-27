using Microsoft.EntityFrameworkCore;

/// <summary>Deletes a report, its flags and its photo together (spec 0015).</summary>
public static class ReportRemoval
{
    public static Task DeleteAsync(
        AppDbContext db, IPhotoStorage photoStorage, FoundPet report, CancellationToken cancellationToken) =>
        // Every step can safely run again if the database connection drops halfway (spec 0016).
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            // The database deletes the flags along with the report.
            await db.FoundPets.Where(p => p.Id == report.Id).ExecuteDeleteAsync(cancellationToken);

            // If this fails, the transaction rolls back and the whole delete can be tried again.
            await photoStorage.DeleteAsync(report.PhotoUrl, report.PhotoPublicId);

            // The photo is gone now, so finish even if the caller hung up.
            await transaction.CommitAsync(CancellationToken.None);
        });
}
