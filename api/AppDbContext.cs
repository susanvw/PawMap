using Microsoft.EntityFrameworkCore;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<FoundPet> FoundPets => Set<FoundPet>();
    public DbSet<ReportFlag> ReportFlags => Set<ReportFlag>();
    public DbSet<BlockedPoster> BlockedPosters => Set<BlockedPoster>();
    public DbSet<HiddenPoster> HiddenPosters => Set<HiddenPoster>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var foundPet = modelBuilder.Entity<FoundPet>();
        foundPet.ToTable(t =>
        {
            t.HasCheckConstraint("CK_FoundPets_Kind", "\"Kind\" IN ('Found', 'Lost')");
            t.HasCheckConstraint("CK_FoundPets_Species", "\"Species\" IN ('Dog', 'Cat', 'Other')");
            t.HasCheckConstraint("CK_FoundPets_Status", "\"Status\" IN ('Open', 'Reunited')");
        });
        foundPet.Property(p => p.Species).HasConversion<string>();
        foundPet.Property(p => p.Kind).HasConversion<string>();
        foundPet.Property(p => p.PetName).HasMaxLength(FoundPetValidation.MaxPetNameLength);
        foundPet.Property(p => p.OwnerDeviceHash).HasMaxLength(64);
        foundPet.Property(p => p.ContactPhone).HasMaxLength(FoundPetValidation.MaxPhoneLength);
        foundPet.Property(p => p.ContactEmail).HasMaxLength(FoundPetValidation.MaxEmailLength);
        foundPet.Property(p => p.SubmissionKey).HasMaxLength(FoundPetEndpoints.MaxSubmissionKeyLength);
        foundPet.HasIndex(p => new { p.OwnerDeviceHash, p.SubmissionKey }).IsUnique();
        foundPet.HasIndex(p => p.Kind);
        foundPet.HasIndex(p => p.OwnerDeviceHash);
        foundPet.HasIndex(p => new { p.Latitude, p.Longitude });
        foundPet.HasIndex(p => p.CreatedAt);

        var flag = modelBuilder.Entity<ReportFlag>();
        flag.ToTable(t => t.HasCheckConstraint(
            "CK_ReportFlags_Reason", "\"Reason\" IN ('Spam', 'Inappropriate', 'WrongLocation', 'Other')"));
        flag.Property(f => f.Reason).HasConversion<string>();
        // The column keeps its original name and size so an API still running during a deploy keeps working.
        flag.Property(f => f.DeviceHash).HasColumnName("DeviceId").HasMaxLength(100);
        flag.Property(f => f.NetworkHash).HasMaxLength(64);
        flag.HasIndex(f => new { f.FoundPetId, f.DeviceHash }).IsUnique();
        flag.HasOne(f => f.FoundPet).WithMany(p => p.Flags).OnDelete(DeleteBehavior.Cascade);

        var blocked = modelBuilder.Entity<BlockedPoster>();
        blocked.Property(b => b.DeviceHash).HasMaxLength(64);
        blocked.HasIndex(b => b.DeviceHash).IsUnique();

        var hidden = modelBuilder.Entity<HiddenPoster>();
        hidden.HasKey(h => new { h.ViewerHash, h.PosterHash });
        hidden.Property(h => h.ViewerHash).HasMaxLength(64);
        hidden.Property(h => h.PosterHash).HasMaxLength(64);
    }
}
