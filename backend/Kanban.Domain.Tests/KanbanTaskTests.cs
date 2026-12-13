using Kanban.Domain.Models;
using Xunit;

namespace Kanban.Domain.Tests;

public sealed class KanbanTaskTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Title_must_not_be_blank(string? title) =>
        Assert.Throws<ArgumentException>(() => new KanbanTask(Guid.NewGuid(), title!));

    [Fact]
    public void Title_is_trimmed_and_status_starts_at_todo()
    {
        var task = new KanbanTask(Guid.NewGuid(), "  Learn EF Core ");
        Assert.Equal("Learn EF Core", task.Title);
        Assert.Equal(KanbanTaskStatus.Todo, task.Status);
    }

    [Fact]
    public void Title_boundary_is_120_after_trimming()
    {
        var task = new KanbanTask(Guid.NewGuid(), " " + new string('a', 120) + " ");
        Assert.Equal(120, task.Title.Length);
        Assert.Throws<ArgumentException>(() => task.Rename(new string('b', 121)));
    }

    [Fact]
    public void Empty_board_id_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new KanbanTask(Guid.Empty, "Task"));

    [Fact]
    public void Status_flow_accepts_expected_transitions()
    {
        var task = new KanbanTask(Guid.NewGuid(), "Task");
        task.MoveTo(KanbanTaskStatus.InProgress);
        task.MoveTo(KanbanTaskStatus.Done);
        task.MoveTo(KanbanTaskStatus.InProgress);
        task.MoveTo(KanbanTaskStatus.Todo);
        Assert.Equal(KanbanTaskStatus.Todo, task.Status);
    }

    [Fact]
    public void Skipping_in_progress_is_rejected()
    {
        var task = new KanbanTask(Guid.NewGuid(), "Task");
        Assert.Throws<InvalidOperationException>(() => task.MoveTo(KanbanTaskStatus.Done));
    }

    [Fact]
    public void Same_status_is_idempotent()
    {
        var task = new KanbanTask(Guid.NewGuid(), "Task");
        task.MoveTo(KanbanTaskStatus.Todo);
        Assert.Equal(KanbanTaskStatus.Todo, task.Status);
    }
}