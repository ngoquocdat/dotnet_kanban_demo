using System.Text.Json.Serialization;
using Kanban.Application.Boards;
using Kanban.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// DI composition root. AddDbContext defaults to Scoped; never inject it into Singleton.
builder.Services.AddDbContext<KanbanDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Kanban") ?? "Data Source=kanban.db"));
builder.Services.AddScoped<IBoardRepository, EfBoardRepository>();
builder.Services.AddScoped<BoardService>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(o => o.AddPolicy("frontend", policy =>
    policy.WithOrigins("http://localhost:5173").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseExceptionHandler(); // Converts unhandled exceptions to ProblemDetails; no stack trace returned.
app.UseCors("frontend");
if (app.Environment.IsDevelopment()) app.MapOpenApi();

// Learning-only initial schema bootstrap. For production prefer committed EF Core migrations.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<KanbanDbContext>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Boards.AnyAsync())
    {
        var board = new Kanban.Domain.Models.Board("Learn .NET Foundations");
        board.AddTask("Read Domain entity and business invariants");
        var inProgress = board.AddTask("Trace request -> Application -> EF Core");
        inProgress.MoveTo(Kanban.Domain.Models.KanbanTaskStatus.InProgress);
        db.Boards.Add(board);
        await db.SaveChangesAsync();
    }
}

var api = app.MapGroup("/api").WithTags("Kanban");
api.MapGet("/boards", async (BoardService service, CancellationToken ct) =>
    Results.Ok(await service.ListAsync(ct)));

api.MapGet("/boards/{id:guid}", async (Guid id, BoardService service, CancellationToken ct) =>
{
    var board = await service.GetAsync(id, ct);
    return board is null ? Results.NotFound() : Results.Ok(board);
});

api.MapPost("/boards", async (CreateBoardRequest request, BoardService service, CancellationToken ct) =>
{
    var id = await service.CreateAsync(request.Name, ct);
    return Results.Created($"/api/boards/{id}", new { id });
});

api.MapPost("/boards/{id:guid}/tasks", async (Guid id, CreateTaskRequest request, BoardService service, CancellationToken ct) =>
{
    var taskId = await service.AddTaskAsync(id, request.Title, ct);
    return taskId is null ? Results.NotFound() : Results.Created($"/api/boards/{id}", new { id = taskId });
});

api.MapPatch("/tasks/{id:guid}/title", async (Guid id, RenameTaskRequest request, BoardService service, CancellationToken ct) =>
    await service.RenameAsync(id, request.Title, ct) ? Results.NoContent() : Results.NotFound());

api.MapPatch("/tasks/{id:guid}/status", async (Guid id, ChangeStatusRequest request, BoardService service, CancellationToken ct) =>
    await service.MoveAsync(id, request.Status, ct) ? Results.NoContent() : Results.NotFound());

// Known domain errors are client mistakes, not HTTP 500. Middleware isolates error translation.
app.Use(async (context, next) =>
{
    try { await next(context); }
    catch (ArgumentException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await Results.Problem(title: "Invalid input", detail: ex.Message, statusCode: 400).ExecuteAsync(context);
    }
    catch (InvalidOperationException ex)
    {
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await Results.Problem(title: "Business rule violation", detail: ex.Message, statusCode: 409).ExecuteAsync(context);
    }
});
app.Run();

// Enables WebApplicationFactory integration tests later.
public partial class Program { }