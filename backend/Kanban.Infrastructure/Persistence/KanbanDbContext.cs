using Kanban.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Infrastructure.Persistence;

public sealed class KanbanDbContext(DbContextOptions<KanbanDbContext> options) : DbContext(options)
{
    public DbSet<Board> Boards => Set<Board>();
    public DbSet<KanbanTask> Tasks => Set<KanbanTask>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IdempotencyRecord>(entity =>
        {
            entity.ToTable("IdempotencyRecords");
            entity.HasKey(x => new { x.Scope, x.Key });
            entity.Property(x => x.Scope).HasMaxLength(100);
            entity.Property(x => x.Key).HasMaxLength(128);
            entity.Property(x => x.Fingerprint).IsRequired();
        });

        modelBuilder.Entity<Board>(entity =>
        {
            entity.ToTable("Boards");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            // Backing field: write access stays on Board.AddTask, not a public mutable List.
            entity.HasMany(x => x.Tasks).WithOne(x => x.Board).HasForeignKey(x => x.BoardId);
            entity.Navigation(x => x.Tasks).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<KanbanTask>(entity =>
        {
            entity.ToTable("Tasks");
            entity.HasKey(x => x.Id);
            // The domain assigns IDs before EF discovers new tasks on tracked boards.
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.Title).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            // Defense in depth: reject invalid enum values even from raw SQL.
            entity.ToTable(t => t.HasCheckConstraint("CK_Tasks_Status", "\"Status\" IN ('Todo','InProgress','Done')"));
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.Property(x => x.CreatedAt).IsRequired();
            entity.HasIndex(x => new { x.BoardId, x.Status });
        });
    }
}
