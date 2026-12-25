using FitHub.Domain.Entities;
using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence;

public class FitHubDbContext : IdentityDbContext<ApplicationUser>
{
    public FitHubDbContext(DbContextOptions<FitHubDbContext> options)
        : base(options)
    {
    }

    public DbSet<MembershipPackage> MembershipPackages => Set<MembershipPackage>();
    public DbSet<DiscountOffer> DiscountOffers => Set<DiscountOffer>();
    public DbSet<DiscountOfferPackage> DiscountOfferPackages => Set<DiscountOfferPackage>();
    public DbSet<DailyPassSetting> DailyPassSettings => Set<DailyPassSetting>();
    public DbSet<CustomerRecord> CustomerRecords => Set<CustomerRecord>();
    public DbSet<CustomerMembership> CustomerMemberships => Set<CustomerMembership>();
    public DbSet<MembershipFreeze> MembershipFreezes => Set<MembershipFreeze>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentItem> PaymentItems => Set<PaymentItem>();
    public DbSet<DailyPass> DailyPasses => Set<DailyPass>();
    public DbSet<StaffAuditLog> StaffAuditLogs => Set<StaffAuditLog>();
    public DbSet<TrainerProfile> TrainerProfiles => Set<TrainerProfile>();
    public DbSet<TrainerShift> TrainerShifts => Set<TrainerShift>();
    public DbSet<TrainerFeeSetting> TrainerFeeSettings => Set<TrainerFeeSetting>();
    public DbSet<TrainerAssignment> TrainerAssignments => Set<TrainerAssignment>();
    public DbSet<TrainerFollowUp> TrainerFollowUps => Set<TrainerFollowUp>();
    public DbSet<TrainerNotification> TrainerNotifications => Set<TrainerNotification>();
    public DbSet<Machine> Machines => Set<Machine>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<PolicySetting> PolicySettings => Set<PolicySetting>();
    public DbSet<CheckIn> CheckIns => Set<CheckIn>();
    public DbSet<CustomerFaceDescriptor> CustomerFaceDescriptors => Set<CustomerFaceDescriptor>();
    public DbSet<MembershipRequest> MembershipRequests => Set<MembershipRequest>();
    public DbSet<TrainerRequest> TrainerRequests => Set<TrainerRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Sets up the Identity tables. Keep this line first.
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FullName).HasMaxLength(100);
            entity.Property(u => u.IsActive).HasDefaultValue(true);
            entity.HasIndex(u => u.PhoneNumber)
                .IsUnique()
                .HasFilter("[PhoneNumber] IS NOT NULL");
        });

        modelBuilder.Entity<StaffAuditLog>(entity =>
        {
            entity.Property(l => l.AdminUserId).HasMaxLength(450);
            entity.Property(l => l.ActorName).HasMaxLength(256);
            entity.Property(l => l.ActorRole).HasMaxLength(50);
            entity.Property(l => l.TargetUserId).HasMaxLength(450);
            entity.Property(l => l.TargetUserName).HasMaxLength(256);
            entity.Property(l => l.TargetRole).HasMaxLength(50);
            entity.Property(l => l.TargetType).HasMaxLength(50);
            entity.Property(l => l.Action).HasMaxLength(50);
            entity.Property(l => l.Details).HasMaxLength(500);
            entity.HasIndex(l => l.CreatedAtUtc);
        });

        modelBuilder.Entity<TrainerProfile>(entity =>
        {
            entity.Property(t => t.UserId).HasMaxLength(450);
            entity.Property(t => t.Certification).HasMaxLength(200);
            entity.Property(t => t.Bio).HasMaxLength(500);
            entity.Property(t => t.PhotoUrl).HasMaxLength(500);
            entity.Property(t => t.FitnessPhotoUrl).HasMaxLength(500);
            entity.Property(t => t.ApprovedPhotoPath).HasMaxLength(500);
            entity.Property(t => t.ApprovedFitnessPhotoPath).HasMaxLength(500);
            entity.Property(t => t.PendingPhotoPath).HasMaxLength(500);
            entity.Property(t => t.PendingPhotoStatus).HasMaxLength(20);
            entity.Property(t => t.PendingFitnessPhotoPath).HasMaxLength(500);
            entity.Property(t => t.PendingFitnessPhotoStatus).HasMaxLength(20);
            entity.Property(t => t.IsActive).HasDefaultValue(true);

            entity.HasOne<ApplicationUser>()
                .WithOne()
                .HasForeignKey<TrainerProfile>(t => t.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(t => t.UserId).IsUnique();
        });

        modelBuilder.Entity<TrainerShift>(entity =>
        {
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_TrainerShifts_Times",
                "[EndTime] > [StartTime]"));

            entity.HasOne(s => s.TrainerProfile)
                .WithMany(t => t.Shifts)
                .HasForeignKey(s => s.TrainerProfileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrainerFeeSetting>(entity =>
        {
            entity.Property(f => f.Id).ValueGeneratedNever();
            entity.Property(f => f.MonthlyFee).HasPrecision(18, 2);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_TrainerFeeSettings_SingleRow", "[Id] = 1");
                t.HasCheckConstraint("CK_TrainerFeeSettings_MonthlyFee", "[MonthlyFee] > 0");
            });
        });

        modelBuilder.Entity<TrainerAssignment>(entity =>
        {
            entity.Property(a => a.AssignedByUserId).HasMaxLength(450);
            entity.Property(a => a.Note).HasMaxLength(300);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_TrainerAssignments_Dates",
                    "[EndDate] IS NULL OR [EndDate] >= [StartDate]");
                t.HasCheckConstraint(
                    "CK_TrainerAssignments_PeriodEndDate",
                    "[PeriodEndDate] IS NULL OR [PeriodEndDate] >= [StartDate]");
            });

            entity.HasIndex(a => a.CustomerRecordId)
                .IsUnique()
                .HasFilter("[EndDate] IS NULL");

            entity.HasIndex(a => new { a.TrainerProfileId, a.EndDate });

            entity.HasOne(a => a.CustomerRecord)
                .WithMany()
                .HasForeignKey(a => a.CustomerRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.TrainerProfile)
                .WithMany()
                .HasForeignKey(a => a.TrainerProfileId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TrainerFollowUp>(entity =>
        {
            entity.Property(f => f.Note).HasMaxLength(500).IsRequired();
            entity.Property(f => f.CreatedByUserId).HasMaxLength(450).IsRequired();

            entity.HasIndex(f => new { f.TrainerProfileId, f.CustomerRecordId, f.FollowedUpAtUtc });

            entity.HasOne(f => f.TrainerProfile)
                .WithMany()
                .HasForeignKey(f => f.TrainerProfileId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(f => f.CustomerRecord)
                .WithMany()
                .HasForeignKey(f => f.CustomerRecordId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DiscountOffer>(entity =>
        {
            entity.Property(o => o.Name).HasMaxLength(100);
            entity.HasIndex(o => o.Name).IsUnique();

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_DiscountOffers_Dates",
                "[EndDate] >= [StartDate]"));
        });

        modelBuilder.Entity<DiscountOfferPackage>(entity =>
        {
            entity.Property(p => p.Percentage).HasPrecision(5, 2);

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_DiscountOfferPackages_Percentage",
                "[Percentage] > 0 AND [Percentage] < 100"));

            entity.HasIndex(p => new { p.DiscountOfferId, p.MembershipPackageId })
                .IsUnique();

            entity.HasOne(p => p.DiscountOffer)
                .WithMany(o => o.Packages)
                .HasForeignKey(p => p.DiscountOfferId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.MembershipPackage)
                .WithMany()
                .HasForeignKey(p => p.MembershipPackageId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MembershipPackage>(entity =>
        {
            entity.Property(p => p.Name).HasMaxLength(100);
            entity.Property(p => p.Price).HasPrecision(18, 2);
            entity.HasIndex(p => p.Name).IsUnique();
        });

        modelBuilder.Entity<DailyPassSetting>(entity =>
        {
            // Only one row is allowed, with Id 1
            entity.Property(s => s.Id).ValueGeneratedNever();
            entity.Property(s => s.Price).HasPrecision(18, 2);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_DailyPassSettings_SingleRow", "[Id] = 1");
                t.HasCheckConstraint("CK_DailyPassSettings_Price", "[Price] > 0");
            });
        });

        modelBuilder.Entity<CustomerRecord>(entity =>
        {
            entity.Property(c => c.FullName).HasMaxLength(100);
            entity.Property(c => c.Phone).HasMaxLength(30);
            entity.Property(c => c.Email).HasMaxLength(256);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(c => c.Phone).IsUnique();
            entity.HasIndex(c => c.UserId).IsUnique();
        });

        modelBuilder.Entity<CustomerMembership>(entity =>
        {
            entity.Property(m => m.RowVersion).IsRowVersion();

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_CustomerMemberships_Dates",
                "[EndDate] >= [StartDate]"));

            entity.HasOne(m => m.CustomerRecord)
                .WithMany()
                .HasForeignKey(m => m.CustomerRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(m => m.MembershipPackage)
                .WithMany()
                .HasForeignKey(m => m.MembershipPackageId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(m => m.CustomerRecordId);
        });

        modelBuilder.Entity<MembershipFreeze>(entity =>
        {
            entity.Property(f => f.Reason).HasMaxLength(300);
            entity.Property(f => f.FrozenByUserId).HasMaxLength(450);
            entity.Property(f => f.UnfrozenByUserId).HasMaxLength(450);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_MembershipFreezes_Dates", "[EndDate] > [StartDate]");
                t.HasCheckConstraint("CK_MembershipFreezes_PlannedDays", "[PlannedDays] >= 3");
            });

            entity.HasOne(f => f.CustomerMembership)
                .WithMany()
                .HasForeignKey(f => f.CustomerMembershipId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(f => new { f.CustomerMembershipId, f.UnfrozenAtUtc });
            entity.HasIndex(f => f.StartDate);
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.Property(p => p.AmountPaid).HasPrecision(18, 2);
            entity.Property(p => p.Currency).HasMaxLength(10);
            entity.Property(p => p.TxRef).HasMaxLength(50);

            entity.HasOne(p => p.CustomerRecord)
                .WithMany()
                .HasForeignKey(p => p.CustomerRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.CustomerMembership)
                .WithMany()
                .HasForeignKey(p => p.CustomerMembershipId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(p => p.ReceivedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(p => p.CustomerMembershipId)
                .IsUnique()
                .HasFilter("[CustomerMembershipId] IS NOT NULL");

            entity.HasIndex(p => p.TxRef)
                .IsUnique()
                .HasFilter("[TxRef] IS NOT NULL");
        });

        modelBuilder.Entity<PaymentItem>(entity =>
        {
            entity.Property(i => i.UnitPrice).HasPrecision(18, 2);
            entity.Property(i => i.OriginalUnitPrice).HasPrecision(18, 2);
            entity.Property(i => i.DiscountPercentage).HasPrecision(5, 2);
            entity.Property(i => i.LineTotal).HasPrecision(18, 2);
            entity.Property(i => i.DailyPassDatesCsv).HasMaxLength(200);

            entity.HasOne(i => i.Payment)
                .WithMany(p => p.Items)
                .HasForeignKey(i => i.PaymentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.DiscountOffer)
                .WithMany()
                .HasForeignKey(i => i.DiscountOfferId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(i => i.DiscountOfferId);
        });

        modelBuilder.Entity<DailyPass>(entity =>
        {
            entity.HasOne(d => d.CustomerRecord)
                .WithMany()
                .HasForeignKey(d => d.CustomerRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(d => d.Payment)
                .WithMany()
                .HasForeignKey(d => d.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(d => new { d.CustomerRecordId, d.PassDate })
                .IsUnique();
        });

        modelBuilder.Entity<Machine>(entity =>
        {
            entity.Property(m => m.Name).HasMaxLength(100);
            entity.Property(m => m.NormalizedName).HasMaxLength(100);
            entity.Property(m => m.ShortDescription).HasMaxLength(300);
            entity.Property(m => m.HowToUseSteps).HasMaxLength(2000);
            entity.Property(m => m.YouTubeUrl).HasMaxLength(500);
            entity.Property(m => m.VideoFileName).HasMaxLength(100);
            entity.Property(m => m.VideoContentType).HasMaxLength(100);
            entity.Property(m => m.ImageFileName).HasMaxLength(100);
            entity.Property(m => m.ImageContentType).HasMaxLength(100);
            entity.Property(m => m.IsActive).HasDefaultValue(true);

            entity.HasIndex(m => m.NormalizedName).IsUnique();
        });

        modelBuilder.Entity<Event>(entity =>
        {
            entity.Property(e => e.Title).HasMaxLength(120);
            entity.Property(e => e.Description).HasMaxLength(2000);
            entity.Property(e => e.Place).HasMaxLength(120);
            entity.Property(e => e.IsCancelled).HasDefaultValue(false);

            entity.HasIndex(e => e.StartsAt);
        });

        modelBuilder.Entity<PolicySetting>(entity =>
        {
            entity.HasKey(s => s.Key);
            entity.Property(s => s.Key).HasMaxLength(100);
            entity.Property(s => s.Value).HasMaxLength(1000);
            entity.Property(s => s.UpdatedByUserId).HasMaxLength(450);
            entity.Property(s => s.UpdatedByName).HasMaxLength(256);
        });

        modelBuilder.Entity<CheckIn>(entity =>
        {
            entity.Property(c => c.CheckedInByUserId).HasMaxLength(450);
            entity.Property(c => c.UndoneByUserId).HasMaxLength(450);
            entity.Property(c => c.UndoReason).HasMaxLength(300);

            entity.HasIndex(c => new { c.CustomerRecordId, c.CheckInDate })
                .IsUnique()
                .HasFilter("[UndoneAtUtc] IS NULL");

            entity.HasIndex(c => c.CheckInDate);

            entity.HasOne(c => c.CustomerRecord)
                .WithMany()
                .HasForeignKey(c => c.CustomerRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.CustomerMembership)
                .WithMany()
                .HasForeignKey(c => c.CustomerMembershipId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.DailyPass)
                .WithMany()
                .HasForeignKey(c => c.DailyPassId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.TrainerProfile)
                .WithMany()
                .HasForeignKey(c => c.TrainerProfileId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CustomerFaceDescriptor>(entity =>
        {
            entity.Property(f => f.DescriptorJson).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(f => f.ModelVersion).HasMaxLength(64).IsRequired();
            entity.Property(f => f.RegisteredByUserId).HasMaxLength(450).IsRequired();

            entity.HasIndex(f => f.CustomerRecordId).IsUnique();

            entity.HasOne(f => f.CustomerRecord)
                .WithOne()
                .HasForeignKey<CustomerFaceDescriptor>(f => f.CustomerRecordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrainerNotification>(entity =>
        {
            entity.Property(n => n.Type).HasMaxLength(50).IsRequired();
            entity.Property(n => n.Title).HasMaxLength(120).IsRequired();
            entity.Property(n => n.Message).HasMaxLength(500).IsRequired();

            entity.HasIndex(n => new { n.TrainerProfileId, n.IsRead, n.CreatedAtUtc });

            entity.HasIndex(n => new { n.TrainerAssignmentId, n.Type })
                .IsUnique()
                .HasFilter("[TrainerAssignmentId] IS NOT NULL AND [Type] = N'PeriodEndingSoon'");

            entity.HasOne(n => n.TrainerProfile)
                .WithMany()
                .HasForeignKey(n => n.TrainerProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(n => n.CustomerRecord)
                .WithMany()
                .HasForeignKey(n => n.CustomerRecordId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(n => n.TrainerAssignment)
                .WithMany()
                .HasForeignKey(n => n.TrainerAssignmentId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<MembershipRequest>(entity =>
        {
            entity.Property(r => r.ReferenceCode).HasMaxLength(20).IsRequired();
            entity.Property(r => r.OriginalPrice).HasPrecision(18, 2);
            entity.Property(r => r.DiscountPercentage).HasPrecision(5, 2);
            entity.Property(r => r.DiscountOfferName).HasMaxLength(150);
            entity.Property(r => r.FinalPrice).HasPrecision(18, 2);
            entity.Property(r => r.Currency).HasMaxLength(10).IsRequired();
            entity.Property(r => r.ResolvedByUserId).HasMaxLength(450);
            entity.Property(r => r.RejectionReason).HasMaxLength(300);
            entity.Property(r => r.RowVersion).IsRowVersion();

            entity.HasIndex(r => r.ReferenceCode).IsUnique();
            entity.HasIndex(r => r.CustomerRecordId)
                .IsUnique()
                .HasFilter("[Status] = 0");
            entity.HasIndex(r => new { r.Status, r.ExpiresAtUtc });

            entity.HasOne(r => r.CustomerRecord)
                .WithMany()
                .HasForeignKey(r => r.CustomerRecordId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(r => r.MembershipPackage)
                .WithMany()
                .HasForeignKey(r => r.MembershipPackageId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<TrainerRequest>(entity =>
        {
            entity.Property(r => r.ReferenceCode).HasMaxLength(20).IsRequired();
            entity.Property(r => r.FeeAmount).HasPrecision(18, 2);
            entity.Property(r => r.Currency).HasMaxLength(10).IsRequired();
            entity.Property(r => r.ResolvedByUserId).HasMaxLength(450);
            entity.Property(r => r.RejectionReason).HasMaxLength(300);
            entity.Property(r => r.RowVersion).IsRowVersion();

            entity.HasIndex(r => r.ReferenceCode).IsUnique();
            entity.HasIndex(r => r.CustomerRecordId)
                .IsUnique()
                .HasFilter("[Status] = 0");
            entity.HasIndex(r => new { r.Status, r.ExpiresAtUtc });

            entity.HasOne(r => r.CustomerRecord)
                .WithMany()
                .HasForeignKey(r => r.CustomerRecordId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(r => r.TrainerProfile)
                .WithMany()
                .HasForeignKey(r => r.TrainerProfileId)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }
}