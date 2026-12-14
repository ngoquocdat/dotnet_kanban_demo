using Kanban.Domain.Models;
using Kanban.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Domain.Tests;

public sealed class ConcurrencyTests
{
    [Fact]
    public async Task Adding_a_task_to_an_existing_board_inserts_the_task()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<KanbanDbContext>().UseSqlite(connection).Options;
        await using var db = new KanbanDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var board = new Board("Existing board");
        db.Boards.Add(board);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var loaded = await db.Boards.Include(b => b.Tasks).SingleAsync();
        var task = loaded.AddTask("New test task #1");
        await db.SaveChangesAsync();

        var saved = await db.Tasks.AsNoTracking().SingleAsync();
        Assert.Equal(task.Id, saved.Id);
        Assert.Equal(board.Id, saved.BoardId);
    }

    [Fact]
    public async Task Two_stale_contexts_cannot_overwrite_each_others_task_transition()
    {
        // An in-memory SQLite connection retains state across independent DbContext scopes.
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<KanbanDbContext>()
            .UseSqlite(connection).Options;
        var board = new Board("Concurrency learning");
        var task = board.AddTask("Shared task");
        task.MoveTo(KanbanTaskStatus.InProgress);

        await using (var seed = new KanbanDbContext(options))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.Boards.Add(board);
            await seed.SaveChangesAsync();
        }

        await using var first = new KanbanDbContext(options);
        await using var second = new KanbanDbContext(options);
        var a = await first.Tasks.SingleAsync(t => t.Id == task.Id);
        var b = await second.Tasks.SingleAsync(t => t.Id == task.Id);

        a.MoveTo(KanbanTaskStatus.Done);
        b.MoveTo(KanbanTaskStatus.Todo);
        await first.SaveChangesAsync();
        // EF emits WHERE Version = originalVersion; no row matches after first commit.
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }
}
