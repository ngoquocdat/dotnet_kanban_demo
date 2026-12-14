# Guided learning — từ Junior đến Middle .NET

## 1. Từng bước HTTP request

1. Kestrel nhận HTTP request; ASP.NET Core middleware chạy theo registration order.
2. Minimal API endpoint bind JSON thành DTO (`CreateTaskRequest`).
3. ASP.NET Core DI scope cung cấp `BoardService` → `IBoardRepository` → `KanbanDbContext`.
4. Application chỉ điều phối use case; Domain `Board.AddTask` tạo Task và validate rule.
5. Infrastructure `EfBoardRepository.SaveAsync` gọi EF Core `SaveChangesAsync`: unit of work ghi dữ liệu.
6. Endpoint trả 201 Created; nếu validation hỏng, middleware chuyển thành 400 ProblemDetails.

## 2. Architecture responsibilities

| Layer | Role | Example |
|---|---|---|
| Domain | Invariants and state transitions; no framework dependencies | `KanbanTask.MoveTo` |
| Application | Coordinate use cases; depend on abstractions | `BoardService`, `IBoardRepository` |
| Infrastructure | EF Core, SQLite, LINQ SQL queries | `EfBoardRepository` |
| API | HTTP contract, middleware, DI composition root | `Program.cs` |

Dependency direction at compile time differs from runtime execution: Application only knows `IBoardRepository`, and DI provides `EfBoardRepository` at runtime. Avoid unnecessary abstract layers for simple CRUD; here layering exists for deliberate learning.

## 3. Foundational knowledge mapped to source

- **C#/.NET:** classes, constructors, sealed, private setters, enum, record, generics, collections, nullability, exception types → Domain and Contracts.
- **SOLID / DIP / IoC / DI:** interface `IBoardRepository`, constructor injection, service scope in `Program.cs`.
- **Singleton vs Scoped vs Transient:** DbContext and repositories are Scoped; never share DbContext across concurrent requests.
- **Async/await:** EF async SQL I/O with `CancellationToken`; does **not** imply a new thread per request. Avoid `.Result` and `.Wait()`.
- **IQueryable vs IEnumerable:** `AsNoTracking().Where().Select().ToListAsync()` executes on DB; materializing first shifts filtering to application memory.
- **Tracking vs no-tracking:** reads use projection + `AsNoTracking`; updates load tracked entities then mutate.
- **EF relationships:** `Board.Tasks` navigation with `HasMany` / `WithOne` / FK; `PropertyAccessMode.Field` for private collection.
- **DbContext / Unit of Work:** one scoped DbContext and a single `SaveChangesAsync` per use case; avoid redundant generic repository abstractions.
- **Middleware / REST:** CORS, exception handler, 200/201/204/400/404/409, ProblemDetails, endpoint routing.
- **DDD:** aggregate root Board enforces AddTask; entity identity is Guid, not value equality.
- **Testing:** xUnit covers invariants and allowed/forbidden transitions without needing SQLite.

## 4. Practice questions

1. Vì sao `BoardService` không phụ thuộc trực tiếp `KanbanDbContext`? Khi nào abstraction không đáng?
2. Khi Singleton giữ một Scoped repository, điều gì có thể xảy ra? Scope validation xử lý ra sao?
3. Giải thích `IQueryable` expression translation → SQL → materialization, so với `IEnumerable`.
4. Vì sao không được dùng chung `DbContext` trong `Task.WhenAll`?
5. Vì sao Domain exception khác infrastructure exception? Khi nào trả 400, 404, 409?
6. EF `AsNoTracking` giúp giảm overhead nào? Với update có nên dùng không?
7. So sánh Domain Entity, DTO và database mapping; vì sao không có bốn model bắt buộc?
8. Vì sao thay đổi Todo → Done bị reject? Nếu yêu cầu biz đổi thì sửa ở đâu?
9. Khi nào phải thay `EnsureCreated` bằng migrations? Chạy `dotnet ef migrations add InitialCreate -p backend/Kanban.Infrastructure -s backend/Kanban.Api` sau khi bỏ `EnsureCreated` và tạo database mới.
10. Để hỗ trợ multi-user, optimistic concurrency, JWT authentication, background event publishing, cần thêm những thành phần nào và vì sao?

## 5. Limitations / next increments

- Current SQLite schema initialization uses `EnsureCreated` solely for zero-setup first run. It cannot be mixed with migrations on the same DB. Production: introduce migrations, remove EnsureCreated, regenerate dev DB.
- SQLite optimistic concurrency uses an app-generated Guid Version and EF Core concurrency token. HTTP 409 means refresh and retry.
- Do not treat input errors and programming errors equivalently; improve error mapping with typed domain exceptions rather than catching all InvalidOperationException.
- Authentication/authorization, Outbox/Domain Events, pagination, background workers, tracing, rate limiting and deployment are exercises — not claimed as implemented.
- React is intentionally small. Most learning time should be spent debugging requests and reviewing Domain/Application/Infrastructure.

## Review fixes

`IdempotencyService` persists key/payload hash and resulting ID in the same transaction as entity creation. `KanbanTask.Version` refreshes on mutations; EF includes the original version in the UPDATE WHERE predicate. The HTTP middleware maps only typed domain failures. CORS and loopback binding reduce accidental exposure but are not authorization. Missing status JSON is rejected by the required property.

SQLite supports ordering UTC DateTime but not arbitrary DateTimeOffset in ORDER BY, so CreatedAt is stored as DateTime.UtcNow. Serialize as UTC, and convert at the presentation boundary.
