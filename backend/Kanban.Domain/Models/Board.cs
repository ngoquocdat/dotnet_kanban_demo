namespace Kanban.Domain.Models;

public sealed class Board
{
    private Board() { } // EF Core materialization.
    private readonly List<KanbanTask> _tasks = [];
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public IReadOnlyCollection<KanbanTask> Tasks => _tasks;

    public Board(string name)
    {
        Id = Guid.NewGuid();
        Rename(name);
    }

    public void Rename(string name)
    {
        var value = name?.Trim();
        if (string.IsNullOrWhiteSpace(value)) throw new DomainValidationException("Board name is required.");
        if (value.Length > 80) throw new DomainValidationException("Board name cannot exceed 80 characters.");
        Name = value;
    }

    public KanbanTask AddTask(string title)
    {
        var task = new KanbanTask(Id, title);
        _tasks.Add(task);
        return task;
    }
}