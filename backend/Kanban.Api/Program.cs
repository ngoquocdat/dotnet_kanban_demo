using Kanban.Application.Boards;
using Kanban.Domain.Models;
using Kanban.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Composition root: Scoped Repository, Use Case and DbContext share one request-owned Unit of Work.
builder.Services.AddDbContext<KanbanDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Kanban") ?? "Data Source=kanban-v2.db"));
builder.Services.AddScoped<IBoardRepository, EfBoardRepository>();
builder.Services.AddScoped<BoardService>();
builder.Services.AddScoped<IdempotencyService>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(options => options.AddOperationTransformer((operation, context, _) =>
{
    if (context.Description.HttpMethod == "POST")
    {
        operation.Parameters ??= [];
        operation.Parameters.Add(new Microsoft.OpenApi.OpenApiParameter
        {
            Name = "Idempotency-Key",
            In = Microsoft.OpenApi.ParameterLocation.Header,
            Required = true,
            Description = "Use a unique key for each creation and reuse it for retries.",
            Schema = new Microsoft.OpenApi.OpenApiSchema
            {
                Type = Microsoft.OpenApi.JsonSchemaType.String, MinLength = 1, MaxLength = 128
            }
        });
    }
    return Task.CompletedTask;
}));
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Explicit deployment origins; no wildcard with sensitive APIs.
var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];
builder.Services.AddCors(options => options.AddPolicy("frontend", p =>
    p.WithOrigins(origins).AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();
app.UseExceptionHandler(); // Unexpected bugs and infrastructure exceptions become HTTP 500.
app.UseCors("frontend");

// Map ONLY known domain failures to 4xx; never catch framework InvalidOperationException generally.
app.Use(async (context, next) =>
{
    try { await next(context); }
    catch (DomainValidationException ex)
    {
        await Results.Problem(title: "Invalid domain input", detail: ex.Message, statusCode: 400).ExecuteAsync(context);
    }
    catch (InvalidTaskTransitionException ex)
    {
        await Results.Problem(title: "Invalid task transition", detail: ex.Message, statusCode: 409).ExecuteAsync(context);
    }
    catch (DbUpdateConcurrencyException)
    {
        await Results.Problem(title: "Concurrent update", detail: "The task changed. Refresh and retry.", statusCode: 409).ExecuteAsync(context);
    }
    catch (IdempotencyConflictException ex)
    {
        await Results.Problem(title: "Idempotency key conflict", detail: ex.Message, statusCode: 409).ExecuteAsync(context);
    }
    catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6)
    {
        // Concurrent SQLite writers can report BUSY/LOCKED; caller may retry with the SAME key.
        context.Response.Headers["Retry-After"] = "1";
        await Results.Problem(title: "Database is busy", statusCode: 503).ExecuteAsync(context);
    }
});
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Kanban API v1"));
}

// Learning-only schema bootstrap; migrate or reset old kanban.db before using this schema.
// Stable primary keys and INSERT OR IGNORE prevent duplicate sample boards across simultaneous seeders.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<KanbanDbContext>();
    await db.Database.EnsureCreatedAsync();
    var boardId = Guid.Parse("7b9e13dd-8bfb-48c5-9a40-ac9feb954a8e");
    var todoId = Guid.Parse("2c4a1131-697c-4e3b-bcf7-f678e8e90630");
    var progressId = Guid.Parse("9a68ea97-1540-437e-b6fa-e764579902bd");
    var now = DateTime.UtcNow;
    await db.Database.ExecuteSqlInterpolatedAsync($"""
        INSERT OR IGNORE INTO "Boards" ("Id","Name")
        VALUES ({boardId},{"Learn .NET Foundations"});
        INSERT OR IGNORE INTO "Tasks" ("Id","BoardId","Title","Status","CreatedAt","Version")
        VALUES ({todoId},{boardId},{"Read Domain entity and business invariants"},{"Todo"},{now},{Guid.Parse("aeeec74e-32b0-42e6-b84f-14abc2ae71b0")});
        INSERT OR IGNORE INTO "Tasks" ("Id","BoardId","Title","Status","CreatedAt","Version")
        VALUES ({progressId},{boardId},{"Trace request -> Application -> EF Core"},{"InProgress"},{now},{Guid.Parse("fd764df1-a9df-4a4d-8589-5ce389373c15")});
        """);
}

var api = app.MapGroup("/api").WithTags("Kanban");
api.MapGet("/boards", async (int? page, int? pageSize, BoardService service, CancellationToken ct) =>
{
    // Defensive bounds prevent unbounded DB materialization and invalid Skip() arithmetic.
    if (page is < 1 or > 100000 || pageSize is < 1 or > 50)
        return Results.BadRequest(new { error = "page must be 1..100000 and pageSize must be 1..50" });
    return Results.Ok(await service.ListAsync(page ?? 1, pageSize ?? 20, ct));
});
api.MapGet("/boards/{id:guid}", async (Guid id, BoardService service, CancellationToken ct) =>
{
    var board = await service.GetAsync(id, ct);
    return board is null ? Results.NotFound() : Results.Ok(board);
});
api.MapGet("/tasks/{id:guid}", async (Guid id, BoardService service, CancellationToken ct) =>
{
    var task = await service.GetTaskAsync(id, ct);
    return task is null ? Results.NotFound() : Results.Ok(task);
});

// POSTs require a stable client-generated key. Durable SQL record and entity creation commit together.
api.MapPost("/boards", async (HttpContext http, CreateBoardRequest request, BoardService service,
    IdempotencyService idempotency, CancellationToken ct) =>
{
    if (!TryIdempotencyKey(http, out var key)) return Results.BadRequest(new { error = "Idempotency-Key header (1..128 chars) is required" });
    var id = await idempotency.ExecuteAsync(key, "board:create", request.Name ?? "",
        async () => await service.CreateAsync(request.Name!, ct), ct);
    return Results.Created($"/api/boards/{id}", new { id });
});
api.MapPost("/boards/{id:guid}/tasks", async (Guid id, HttpContext http, CreateTaskRequest request,
    BoardService service, IdempotencyService idempotency, CancellationToken ct) =>
{
    if (!TryIdempotencyKey(http, out var key)) return Results.BadRequest(new { error = "Idempotency-Key header (1..128 chars) is required" });
    var taskId = await idempotency.ExecuteAsync(key, $"task:create:{id}", request.Title ?? "",
        () => service.AddTaskAsync(id, request.Title!, ct), ct);
    return taskId is null ? Results.NotFound() : Results.Created($"/api/tasks/{taskId}", new { id = taskId });
});
api.MapPatch("/tasks/{id:guid}/title", async (Guid id, RenameTaskRequest request, BoardService service, CancellationToken ct) =>
    await service.RenameAsync(id, request.Title, ct) ? Results.NoContent() : Results.NotFound());
api.MapPatch("/tasks/{id:guid}/status", async (Guid id, ChangeStatusRequest request, BoardService service, CancellationToken ct) =>
    await service.MoveAsync(id, request.Status, ct) ? Results.NoContent() : Results.NotFound());

app.Run();

static bool TryIdempotencyKey(HttpContext context, out string key)
{
    key = context.Request.Headers["Idempotency-Key"].ToString();
    return key.Length is >= 1 and <= 128 && !string.IsNullOrWhiteSpace(key);
}

// WebApplicationFactory integration tests use this entry point.
public partial class Program { }
