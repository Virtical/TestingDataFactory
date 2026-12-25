using MassTransit;
using Microsoft.EntityFrameworkCore;
using TestingDataFactory.Configuration;
using TestingDataFactory.Datasets;
using TestingDataFactory.Projects;
using TestingDataFactory.Users;
using TestingDataFactory.Specifications;

namespace TestingDataFactory.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<SpecificationJob> SpecificationJobs => Set<SpecificationJob>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectChatEntry> ProjectChatEntries => Set<ProjectChatEntry>();
    public DbSet<DatasetArtifact> DatasetArtifacts => Set<DatasetArtifact>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(DatabaseConfiguration.DefaultSchemaName);
        modelBuilder.AddTransactionalOutboxEntities();

        modelBuilder.Entity<SpecificationJob>(job =>
        {
            job.HasKey(j => j.JobId);
            job.Property(j => j.JobId).ValueGeneratedNever();
            job.Property(j => j.Status).HasConversion<string>().HasMaxLength(32);
            job.HasOne<User>()
                .WithMany()
                .HasForeignKey(j => j.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<User>(user =>
        {
            user.HasIndex(u => u.Email).IsUnique();
            user.Property(u => u.FirstName).HasMaxLength(100);
            user.Property(u => u.LastName).HasMaxLength(100);
            user.Property(u => u.Email).HasMaxLength(256);
        });

        modelBuilder.Entity<Project>(project =>
        {
            project.Property(p => p.Id).ValueGeneratedNever();
            project.Property(p => p.Name).HasMaxLength(Project.MaxNameLength);
            project.Property(p => p.BuilderDocument).HasColumnType("jsonb");
            project.Property(p => p.EditorView).HasMaxLength(16);
            project.Property(p => p.Revision).IsConcurrencyToken();
            project.HasIndex(p => new { p.UserId, p.UpdatedAt, p.Id }).IsDescending(false, true, false);
            project.HasOne<User>()
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProjectChatEntry>(entry =>
        {
            entry.HasKey(e => new { e.ProjectId, e.Revision });
            entry.Property(e => e.BuilderDocument).HasColumnType("jsonb");
            entry.HasOne<Project>().WithMany().HasForeignKey(e => e.ProjectId);
            entry.HasOne(e => e.Job).WithOne().HasForeignKey<ProjectChatEntry>(e => e.JobId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DatasetArtifact>(artifact =>
        {
            artifact.Property(a => a.Id).ValueGeneratedNever();
            artifact.HasIndex(a => new { a.ProjectId, a.CreatedAt, a.Id })
                .IsDescending(false, true, false)
                .HasFilter("\"StoredAt\" IS NOT NULL");
            artifact.HasIndex(a => a.UserId);
            artifact.HasOne<Project>()
                .WithMany()
                .HasForeignKey(a => a.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);
            artifact.HasOne<User>()
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
