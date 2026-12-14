# Kanban Lab — .NET Backend Foundations

A **backend-first** full-stack educational Kanban application. The focus is understanding *why* code exists and tracing an HTTP request through ASP.NET Core, dependency injection, application use cases, Domain invariants, EF Core, and SQLite.

## Stack

- **Backend:** .NET 10 LTS, ASP.NET Core Minimal API, EF Core 10, SQLite, xUnit
- **Frontend:** React 19, TypeScript, Vite
- **Architecture:** Domain -> Application abstractions <- Infrastructure; API is composition root.

## Run locally

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), Node.js 22+, npm.

Terminal 1:
```bash
dotnet run --project backend/Kanban.Api --urls http://127.0.0.1:5080
```

Open [Swagger UI](http://127.0.0.1:5080/swagger) to try the API. The local launch profile enables Development and disables automatic configuration reload. Restart the API after changing appsettings.json. For POST requests, supply a unique `Idempotency-Key` per creation.

Terminal 2:
```bash
cd frontend
npm install
npm run dev
```

Open http://localhost:5173. The database is created automatically and sample tasks are seeded the first time. Both Linux and Windows can use the same commands.

## Run tests

```bash
dotnet test backend/Kanban.Domain.Tests/Kanban.Domain.Tests.csproj
cd frontend && npm run build
```

**Verification:** CI builds the backend/frontend, runs xUnit and executes HTTP smoke tests against a real SQLite database. Manual browser testing remains separate.

## Endpoints

| Method | Route | Purpose |
|---|---|---|
| GET | /api/boards | List boards |
| GET | /api/boards/{id} | Read board |
| POST | /api/boards | Create board |
| POST | /api/boards/{id}/tasks | Add task |
| PATCH | /api/tasks/{id}/title | Rename task |
| PATCH | /api/tasks/{id}/status | Transition task |

Examples:
```bash
curl http://localhost:5080/api/boards
curl -X POST http://localhost:5080/api/boards -H "Content-Type: application/json" -d '{"name":"Demo"}'
```

Valid workflow: Todo → InProgress → Done, with InProgress → Todo and Done → InProgress allowed. Skipping directly from Todo → Done returns 409.

## Learning guide

Read [docs/LEARNING.md](docs/LEARNING.md) for a request walkthrough, mapping from foundational topics to specific files, exercises, and trade-offs. Inline comments document decisions that affect business behavior or runtime semantics.

This is a **learning demo, not a production template**: schema bootstraps with `EnsureCreatedAsync`, there is no authentication, distributed messaging, durable event bus, or production-grade concurrency handling. These are intentional next learning exercises, not completed features.

## Review hardening

- POST requires `Idempotency-Key` (1–128 chars); same key and payload reuse the original resource, different payload returns 409.
- SQLite tasks have an EF Core Guid concurrency token (`Version`); stale updates return 409.
- GET `/api/boards?page=1&pageSize=20` supports up to 50 boards per page and caps task previews at 100 per board. GET `/api/boards/{id}` also caps task previews at 100.
- GET `/api/tasks/{id}` matches the Location header returned by task creation.
- Configure CORS with `Cors__AllowedOrigins__0=https://frontend.example`. This is NOT authentication; do not expose the anonymous demo publicly.
- New `kanban-v2.db` is deliberately separate from the old dev schema. `EnsureCreated` does not migrate existing schemas.
- Vite binds to 127.0.0.1; API should also use loopback in local development.
- Example board create: `curl -X POST http://127.0.0.1:5080/api/boards -H 'Content-Type: application/json' -H 'Idempotency-Key: board-demo-1' -d '{"name":"Demo"}'`.
