/// <summary>Deletes a report, its flags and its photo together (spec 0015).</summary>
public static class ReportRemoval
{
    public static async Task DeleteAsync(
        AppDbContext db, IPhotoStorage photoStorage, FoundPet report, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.FoundPets.Remove(report);
        await db.SaveChangesAsync(cancellationToken);

        // If this fails, the transaction rolls back and the whole delete can be tried again.
        await photoStorage.DeleteAsync(report.PhotoUrl, report.PhotoPublicId);

        // The photo is gone now, so finish even if the caller hung up.
        await transaction.CommitAsync(CancellationToken.None);
    }
}
