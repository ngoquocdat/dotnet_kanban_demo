using Kanban.Domain.Models;

namespace Kanban.Application.Boards;

// DTOs keep persistence entities and HTTP JSON contracts separated.
public sealed record TaskDto(Guid Id, string Title, KanbanTaskStatus Status);
public sealed record BoardDto(Guid Id, string Name, IReadOnlyList<TaskDto> Tasks);
public sealed record CreateBoardRequest(string Name);
public sealed record CreateTaskRequest(string Title);
public sealed record RenameTaskRequest(string Title);
// required means omitted status JSON fails binding with HTTP 400 (not the Todo enum default).
public sealed class ChangeStatusRequest { public required KanbanTaskStatus Status { get; init; } }
public sealed record PageOfBoards(IReadOnlyList<BoardDto> Items, int Page, int PageSize, bool HasMore);

public interface IBoardRepository
{
    Task<PageOfBoards> ListAsync(int page, int pageSize, CancellationToken ct);
    Task<TaskDto?> FindTaskAsync(Guid id, CancellationToken ct);
    Task<BoardDto?> FindAsync(Guid id, CancellationToken ct);
    Task<Board?> LoadTrackedAsync(Guid id, CancellationToken ct);
    Task<KanbanTask?> LoadTaskTrackedAsync(Guid taskId, CancellationToken ct);
    void Add(Board board);
    Task SaveAsync(CancellationToken ct);
}

// Application use case orchestrates entities and repository abstractions.
// The interface points inward; Infrastructure supplies an implementation at runtime.
public sealed class BoardService(IBoardRepository repository)
{
    public Task<PageOfBoards> ListAsync(int page, int pageSize, CancellationToken ct) => repository.ListAsync(page, pageSize, ct);
    public Task<TaskDto?> GetTaskAsync(Guid id, CancellationToken ct) => repository.FindTaskAsync(id, ct);
    public Task<BoardDto?> GetAsync(Guid id, CancellationToken ct) => repository.FindAsync(id, ct);

    public async Task<Guid> CreateAsync(string name, CancellationToken ct)
    {
        var board = new Board(name);
        repository.Add(board);
        await repository.SaveAsync(ct);
        return board.Id;
    }

    public async Task<Guid?> AddTaskAsync(Guid boardId, string title, CancellationToken ct)
    {
        var board = await repository.LoadTrackedAsync(boardId, ct);
        if (board is null) return null;
        var task = board.AddTask(title); // Domain owns validation, not the endpoint.
        await repository.SaveAsync(ct); // DbContext's SaveChanges = one Unit of Work.
        return task.Id;
    }

    public async Task<bool> RenameAsync(Guid taskId, string title, CancellationToken ct)
    {
        var task = await repository.LoadTaskTrackedAsync(taskId, ct);
        if (task is null) return false;
        task.Rename(title);
        await repository.SaveAsync(ct);
        return true;
    }

    public async Task<bool> MoveAsync(Guid taskId, KanbanTaskStatus next, CancellationToken ct)
    {
        var task = await repository.LoadTaskTrackedAsync(taskId, ct);
        if (task is null) return false;
        task.MoveTo(next);
        await repository.SaveAsync(ct);
        return true;
    }
}