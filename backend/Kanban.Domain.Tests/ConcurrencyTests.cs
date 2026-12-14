using Kanban.Domain.Models;
using Kanban.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Domain.Tests;

public sealed class ConcurrencyTests
{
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
