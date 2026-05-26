using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Cerebroid.Api.Data;

public sealed class CerebroidDbContext(DbContextOptions<CerebroidDbContext> options) : DbContext(options)
{
    private static readonly ValueConverter<DateTimeOffset, long> DateTimeOffsetTicksConverter = new(
        v => v.UtcTicks,
        v => new DateTimeOffset(v, TimeSpan.Zero));

    public DbSet<ScheduledMembership> ScheduledMemberships => Set<ScheduledMembership>();
    public DbSet<ScheduledMembershipBatch> ScheduledMembershipBatches => Set<ScheduledMembershipBatch>();
    public DbSet<ScheduledMembershipBatchMember> ScheduledMembershipBatchMembers => Set<ScheduledMembershipBatchMember>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ScheduledMembershipBatch>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Status)
                .HasConversion(new EnumToStringConverter<ScheduledMembershipStatus>())
                .HasMaxLength(32);
            e.Property(x => x.StartsAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.EndsAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.CreatedAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.StartedAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.CompletedAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.LastError).HasMaxLength(2048);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.GroupId);
            e.HasMany(x => x.Members)
                .WithOne(x => x.Batch)
                .HasForeignKey(x => x.BatchId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ScheduledMembershipBatchMember>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Status)
                .HasConversion(new EnumToStringConverter<ScheduledMembershipStatus>())
                .HasMaxLength(32);
            e.Property(x => x.EndsAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.AddedAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.RemovedAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.UserDisplayName).HasMaxLength(256);
            e.Property(x => x.UserPrincipalName).HasMaxLength(256);
            e.Property(x => x.LastError).HasMaxLength(2048);
            e.HasIndex(x => new { x.BatchId, x.UserId }).IsUnique();
            e.HasIndex(x => x.Status);
        });

        modelBuilder.Entity<ScheduledMembership>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Status)
                .HasConversion(new EnumToStringConverter<ScheduledMembershipStatus>())
                .HasMaxLength(32);
            e.Property(x => x.StartsAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.EndsAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.CreatedAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.AddedAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.RemovedAt).HasConversion(DateTimeOffsetTicksConverter);
            e.Property(x => x.UserDisplayName).HasMaxLength(256);
            e.Property(x => x.UserPrincipalName).HasMaxLength(256);
            e.Property(x => x.LastError).HasMaxLength(2048);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => new { x.Status, x.StartsAt });
            e.HasIndex(x => new { x.Status, x.EndsAt });
        });
    }
}
