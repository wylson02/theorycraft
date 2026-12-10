using Microsoft.EntityFrameworkCore;
using Theorycraft.Data.Entities;

namespace Theorycraft.Data;

public class TheorycraftDbContext(DbContextOptions<TheorycraftDbContext> options) : DbContext(options)
{
    public DbSet<Patch> Patches => Set<Patch>();

    public DbSet<PatchFile> PatchFiles => Set<PatchFile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Patch>(patch =>
        {
            patch.Property(p => p.Version).HasMaxLength(32).IsRequired();
            patch.HasIndex(p => p.Version).IsUnique();
            patch.Property(p => p.IngestedAt).IsRequired();

            patch.HasMany(p => p.Files)
                .WithOne(f => f.Patch)
                .HasForeignKey(f => f.PatchId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PatchFile>(file =>
        {
            file.Property(f => f.Kind).HasConversion<string>().HasMaxLength(32);
            file.Property(f => f.Content).HasColumnType("jsonb").IsRequired();
            file.HasIndex(f => new { f.PatchId, f.Kind }).IsUnique();
        });
    }
}
