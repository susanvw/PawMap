using Microsoft.EntityFrameworkCore;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<FoundPet> FoundPets => Set<FoundPet>();
    public DbSet<ReportFlag> ReportFlags => Set<ReportFlag>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var foundPet = modelBuilder.Entity<FoundPet>();
        foundPet.Property(p => p.Species).HasConversion<string>();
        foundPet.Property(p => p.Kind).HasConversion<string>();
        foundPet.Property(p => p.PetName).HasMaxLength(FoundPetValidation.MaxPetNameLength);
        foundPet.Property(p => p.OwnerDeviceHash).HasMaxLength(64);
        foundPet.Property(p => p.ContactPhone).HasMaxLength(30);
        foundPet.Property(p => p.ContactEmail).HasMaxLength(FoundPetValidation.MaxEmailLength);
        foundPet.HasIndex(p => p.Kind);
        foundPet.HasIndex(p => p.OwnerDeviceHash);
        foundPet.HasIndex(p => new { p.Latitude, p.Longitude });
        foundPet.HasIndex(p => p.CreatedAt);

        var flag = modelBuilder.Entity<ReportFlag>();
        flag.Property(f => f.Reason).HasConversion<string>();
        flag.Property(f => f.DeviceId).HasMaxLength(100);
        flag.HasIndex(f => new { f.FoundPetId, f.DeviceId }).IsUnique();
        flag.HasOne(f => f.FoundPet).WithMany(p => p.Flags).OnDelete(DeleteBehavior.Cascade);
    }
}
