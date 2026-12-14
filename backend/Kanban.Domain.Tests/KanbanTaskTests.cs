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
        Assert.Throws<DomainValidationException>(() => new KanbanTask(Guid.NewGuid(), title!));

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
        Assert.Throws<DomainValidationException>(() => task.Rename(new string('b', 121)));
    }

    [Fact]
    public void Empty_board_id_is_rejected() =>
        Assert.Throws<DomainValidationException>(() => new KanbanTask(Guid.Empty, "Task"));

    [Fact]
    public void Status_flow_accepts_expected_transitions()
    {
        var task = new KanbanTask(Guid.NewGuid(), "Task");
        task.MoveTo(KanbanTaskStatus.InProgress);
        Assert.Equal(KanbanTaskStatus.InProgress, task.Status);
        task.MoveTo(KanbanTaskStatus.Done);
        Assert.Equal(KanbanTaskStatus.Done, task.Status);
        task.MoveTo(KanbanTaskStatus.InProgress);
        Assert.Equal(KanbanTaskStatus.InProgress, task.Status);
        task.MoveTo(KanbanTaskStatus.Todo);
        Assert.Equal(KanbanTaskStatus.Todo, task.Status);
    }

    [Fact]
    public void Skipping_in_progress_is_rejected()
    {
        var task = new KanbanTask(Guid.NewGuid(), "Task");
        Assert.Throws<InvalidTaskTransitionException>(() => task.MoveTo(KanbanTaskStatus.Done));
    }

    [Fact]
    public void Mutations_refresh_optimistic_concurrency_version()
    {
        var task = new KanbanTask(Guid.NewGuid(), "Initial");
        var old = task.Version;
        task.MoveTo(KanbanTaskStatus.InProgress);
        Assert.NotEqual(old, task.Version);
        old = task.Version;
        task.Rename("Changed");
        Assert.NotEqual(old, task.Version);
    }

    [Fact]
    public void Same_status_is_idempotent()
    {
        var task = new KanbanTask(Guid.NewGuid(), "Task");
        task.MoveTo(KanbanTaskStatus.Todo);
        Assert.Equal(KanbanTaskStatus.Todo, task.Status);
    }
}