using CodeViva.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeViva.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Submission> Submissions => Set<Submission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Submission>(entity =>
        {
            entity.ToTable("Submissions");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Title).IsRequired().HasMaxLength(150);
            entity.Property(s => s.Code).IsRequired().HasMaxLength(10000);
            entity.Property(s => s.RisksJson).IsRequired().HasDefaultValue("[]");
            entity.Property(s => s.QuestionsJson).IsRequired().HasDefaultValue("[]");
            entity.Property(s => s.Result).IsRequired().HasMaxLength(20).HasDefaultValue("PENDING");
            entity.Property(s => s.ErrorMessage).HasMaxLength(500);
            entity.Property(s => s.OriginalResult).HasMaxLength(20);
            entity.Property(s => s.OverrideReason).HasMaxLength(500);
            entity.Property(s => s.CreatedAt).IsRequired();
        });
    }
}
