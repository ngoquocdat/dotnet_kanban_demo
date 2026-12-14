namespace Kanban.Domain.Models;

public enum KanbanTaskStatus { Todo, InProgress, Done }

// Domain entity: owns business invariants, independent of EF Core and HTTP.
public sealed class KanbanTask
{
    private KanbanTask() { } // EF Core requires a constructor for materialization.
    public Guid Id { get; private set; }
    public Guid BoardId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public KanbanTaskStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    // SQLite-friendly optimistic concurrency token; unlike SQL Server rowversion it is application-managed.
    public Guid Version { get; private set; } = Guid.NewGuid();
    public Board Board { get; private set; } = null!; // EF navigation, not a DB relationship rule.

    public KanbanTask(Guid boardId, string title)
    {
        if (boardId == Guid.Empty) throw new DomainValidationException("Board ID is required.");
        Id = Guid.NewGuid();
        BoardId = boardId;
        CreatedAt = DateTimeOffset.UtcNow;
        Rename(title);
        Status = KanbanTaskStatus.Todo;
    }

    public void Rename(string title)
    {
        // Validate after Trim: whitespace does not count toward business length limit.
        var value = title?.Trim();
        if (string.IsNullOrWhiteSpace(value)) throw new DomainValidationException("Title is required.");
        if (value.Length > 120) throw new DomainValidationException("Title must be 120 characters or fewer.");
        if (Title != value) { Title = value; Version = Guid.NewGuid(); }
    }

    public void MoveTo(KanbanTaskStatus next)
    {
        if (!Enum.IsDefined(next)) throw new DomainValidationException("Unknown task status.");
        // Workflow rule: Todo -> InProgress; InProgress -> Todo/Done; Done -> InProgress.
        if (Status == next) return; // Idempotent updates simplify retries from the frontend.
        var valid = (Status, next) switch
        {
            (KanbanTaskStatus.Todo, KanbanTaskStatus.InProgress) => true,
            (KanbanTaskStatus.InProgress, KanbanTaskStatus.Todo or KanbanTaskStatus.Done) => true,
            (KanbanTaskStatus.Done, KanbanTaskStatus.InProgress) => true,
            _ => false
        };
        if (!valid) throw new InvalidTaskTransitionException($"Invalid transition: {Status} -> {next}.");
        Status = next;
        Version = Guid.NewGuid();
    }
}