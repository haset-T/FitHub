using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence;

public class FitHubDbContext : DbContext
{
    public FitHubDbContext(DbContextOptions<FitHubDbContext> options)
        : base(options)
    {
    }

    public DbSet<MembershipPackage> MembershipPackages => Set<MembershipPackage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<MembershipPackage>(entity =>
        {
            entity.Property(p => p.Name).HasMaxLength(100);
            entity.Property(p => p.Price).HasPrecision(18, 2);
            entity.HasIndex(p => p.Name).IsUnique();
        });
    }
}