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
dotnet run --project backend/Kanban.Api --urls http://localhost:5080
```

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

**Verification status:** GitHub Actions has successfully built the .NET backend and React frontend and run the xUnit domain tests. The application has not yet been manually smoke-tested via a running browser and API. Review CI before merging.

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
