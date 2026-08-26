using Microsoft.EntityFrameworkCore;
using AskMyData.Api.Models;

namespace AskMyData.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<JobApplication> JobApplications => Set<JobApplication>();
    public DbSet<ApplicationStatus> ApplicationStatuses => Set<ApplicationStatus>();
    public DbSet<Keyword> Keywords => Set<Keyword>();
    // public DbSet<Resume> Resumes => Set<Resume>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<JobApplication>()
            .HasMany(j => j.Keywords)
            .WithMany(k => k.JobApplications);

        modelBuilder.Entity<ApplicationStatus>().HasData(
            new ApplicationStatus { Id = 1, Name = "Applied" },
            new ApplicationStatus { Id = 2, Name = "Interviewing" },
            new ApplicationStatus { Id = 3, Name = "Offer" },
            new ApplicationStatus { Id = 4, Name = "Rejected" },
            new ApplicationStatus { Id = 5, Name = "Withdrawn" }
        );
    }
}