using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Models;

namespace Raqeeb.Api.Data;

public class RaqeebDbContext(DbContextOptions<RaqeebDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<AiTool> AiTools => Set<AiTool>();
    public DbSet<ToolReview> ToolReviews => Set<ToolReview>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<UsageRecord> UsageRecords => Set<UsageRecord>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    private static readonly DateTime SeedDate = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Store enums as readable text ("Approved") instead of numbers (1).
        builder.Properties<RiskLevel>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<ToolStatus>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<ReviewDecision>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<IncidentSeverity>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<IncidentCategory>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<IncidentStatus>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(user =>
        {
            user.Property(u => u.FullName).HasMaxLength(100).IsRequired();
            user.HasOne(u => u.Department)
                .WithMany(d => d.Users)
                .HasForeignKey(u => u.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Department>(department =>
        {
            department.Property(d => d.Name).HasMaxLength(80).IsRequired();
            department.HasIndex(d => d.Name).IsUnique();
            department.HasData(
                new Department { Id = 1, Name = "Finance", CreatedAt = SeedDate },
                new Department { Id = 2, Name = "Human Resources", CreatedAt = SeedDate },
                new Department { Id = 3, Name = "Customer Service", CreatedAt = SeedDate },
                new Department { Id = 4, Name = "Information Technology", CreatedAt = SeedDate },
                new Department { Id = 5, Name = "Legal and Compliance", CreatedAt = SeedDate });
        });

        builder.Entity<AiTool>(tool =>
        {
            tool.Property(t => t.Name).HasMaxLength(100).IsRequired();
            tool.Property(t => t.Vendor).HasMaxLength(100).IsRequired();
            tool.Property(t => t.Purpose).HasMaxLength(1000).IsRequired();
            tool.Property(t => t.AssessmentNotes).HasMaxLength(2000);

            tool.HasOne(t => t.Department).WithMany(d => d.Tools)
                .HasForeignKey(t => t.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            tool.HasOne(t => t.RequestedBy).WithMany()
                .HasForeignKey(t => t.RequestedById).OnDelete(DeleteBehavior.Restrict);
            tool.HasOne(t => t.AssessedBy).WithMany()
                .HasForeignKey(t => t.AssessedById).OnDelete(DeleteBehavior.Restrict);

            tool.HasIndex(t => t.Status);
            tool.HasIndex(t => new { t.DepartmentId, t.Status });
        });

        builder.Entity<ToolReview>(review =>
        {
            review.Property(r => r.Notes).HasMaxLength(2000);
            review.HasOne(r => r.AiTool).WithMany(t => t.Reviews)
                .HasForeignKey(r => r.AiToolId).OnDelete(DeleteBehavior.Restrict);
            review.HasOne(r => r.Reviewer).WithMany()
                .HasForeignKey(r => r.ReviewerId).OnDelete(DeleteBehavior.Restrict);

            // The database itself guarantees an officer can't review the same tool twice.
            review.HasIndex(r => new { r.AiToolId, r.ReviewerId }).IsUnique();
        });

        builder.Entity<ApiKey>(key =>
        {
            key.Property(k => k.Name).HasMaxLength(100).IsRequired();
            key.Property(k => k.Prefix).HasMaxLength(16).IsRequired();
            key.Property(k => k.KeyHash).HasMaxLength(64).IsRequired();
            key.HasIndex(k => k.KeyHash).IsUnique();
            key.HasOne(k => k.AiTool).WithMany(t => t.ApiKeys)
                .HasForeignKey(k => k.AiToolId).OnDelete(DeleteBehavior.Restrict);
            key.HasOne(k => k.CreatedBy).WithMany()
                .HasForeignKey(k => k.CreatedById).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UsageRecord>(usage =>
        {
            usage.HasOne(u => u.ApiKey).WithMany(k => k.Usage)
                .HasForeignKey(u => u.ApiKeyId).OnDelete(DeleteBehavior.Cascade);

            // One counter row per key per day; the gateway relies on this for atomic counting.
            usage.HasIndex(u => new { u.ApiKeyId, u.Day }).IsUnique();
        });

        builder.Entity<Incident>(incident =>
        {
            incident.Property(i => i.Description).HasMaxLength(2000).IsRequired();
            incident.Property(i => i.ResolutionNotes).HasMaxLength(2000);
            incident.HasOne(i => i.AiTool).WithMany(t => t.Incidents)
                .HasForeignKey(i => i.AiToolId).OnDelete(DeleteBehavior.Restrict);
            incident.HasOne(i => i.ReportedBy).WithMany()
                .HasForeignKey(i => i.ReportedById).OnDelete(DeleteBehavior.Restrict);
            incident.HasOne(i => i.ResolvedBy).WithMany()
                .HasForeignKey(i => i.ResolvedById).OnDelete(DeleteBehavior.Restrict);

            incident.HasIndex(i => new { i.Status, i.Severity });
            incident.HasIndex(i => new { i.Status, i.DueAt });
        });

        builder.Entity<AuditLog>(log =>
        {
            log.Property(l => l.Action).HasMaxLength(60).IsRequired();
            log.Property(l => l.EntityType).HasMaxLength(60).IsRequired();
            log.Property(l => l.EntityId).HasMaxLength(100).IsRequired();
            log.Property(l => l.ActorEmail).HasMaxLength(256);
            log.Property(l => l.Details).HasMaxLength(4000);
            log.Property(l => l.CorrelationId).HasMaxLength(100);
            log.HasIndex(l => l.Timestamp);
            log.HasIndex(l => new { l.EntityType, l.EntityId });
            log.HasIndex(l => l.ActorId);
        });

        builder.Entity<RefreshToken>(token =>
        {
            token.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasOne(t => t.User).WithMany(u => u.RefreshTokens)
                .HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<IdentityRole>().HasData(AppRoles.All.Select((role, index) => new IdentityRole
        {
            Id = $"role-{index + 1}",
            Name = role,
            NormalizedName = role,
            ConcurrencyStamp = $"role-{index + 1}"
        }));
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardAuditTrail();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GuardAuditTrail();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>The audit trail is append-only: entries can be added, never changed or removed.</summary>
    private void GuardAuditTrail()
    {
        var tampered = ChangeTracker.Entries<AuditLog>()
            .Any(e => e.State is EntityState.Modified or EntityState.Deleted);

        if (tampered)
        {
            throw new InvalidOperationException("Audit log entries are append-only and cannot be modified or deleted.");
        }
    }
}
