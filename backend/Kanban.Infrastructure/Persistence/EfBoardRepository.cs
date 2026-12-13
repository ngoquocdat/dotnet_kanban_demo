using Kanban.Application.Boards;
using Kanban.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Infrastructure.Persistence;

// Scoped repository shares a Scoped DbContext per HTTP request; DbContext is NOT thread-safe.
public sealed class EfBoardRepository(KanbanDbContext db) : IBoardRepository
{
    public async Task<IReadOnlyList<BoardDto>> ListAsync(CancellationToken ct) =>
        await db.Boards.AsNoTracking().OrderBy(b => b.Name)
            .Select(b => new BoardDto(b.Id, b.Name,
                b.Tasks.OrderBy(t => t.CreatedAt)
                    .Select(t => new TaskDto(t.Id, t.Title, t.Status)).ToList()))
            .ToListAsync(ct);

    public Task<BoardDto?> FindAsync(Guid id, CancellationToken ct) =>
        db.Boards.AsNoTracking().Where(b => b.Id == id)
            .Select(b => new BoardDto(b.Id, b.Name,
                b.Tasks.OrderBy(t => t.CreatedAt)
                    .Select(t => new TaskDto(t.Id, t.Title, t.Status)).ToList()))
            .FirstOrDefaultAsync(ct);

    // Tracking is intentionally enabled for writes: EF's ChangeTracker detects mutations.
    public Task<Board?> LoadTrackedAsync(Guid id, CancellationToken ct) =>
        db.Boards.Include(b => b.Tasks).FirstOrDefaultAsync(b => b.Id == id, ct);

    public Task<KanbanTask?> LoadTaskTrackedAsync(Guid taskId, CancellationToken ct) =>
        db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);

    public void Add(Board board) => db.Boards.Add(board);
    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}