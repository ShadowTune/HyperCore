using Microsoft.EntityFrameworkCore;

// Describes how C# objects map to database tables.
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Job> Jobs => Set<Job>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var job = modelBuilder.Entity<Job>();
        job.HasKey(j => j.Id);
        job.Property(j => j.Type).HasMaxLength(50);
        job.Property(j => j.Status).HasConversion<string>().HasMaxLength(20);   // readable in SQL
        job.HasIndex(j => new { j.Status, j.CreatedAt });   // "oldest queued job"
        job.HasIndex(j => j.BatchId);
    }
}
