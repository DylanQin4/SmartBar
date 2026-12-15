# AGENTS.md

We're building the app described in @docs/SPEC.md @docs/BUISNESS_RULES.md and @docs/BOUNDED_CONTEXT.md. Read that file for general architectural tasks or to double-check the exact database structure, tech stack or application architecture. Keep your replies extremely concise and focus on conveying the key information. No unnecessary fluff, no long code snippets.

Whenever working with any third-party library or something similar, you MUST look up the official documentation to ensure that you're working with up-to-date information.
Use the DocsExplorer subagent for efficient documentation lookup.

This file provides guidance to Codex (Codex.ai/code) when working with code in this repository.

## Build & Run

```bash
# Build entire solution
dotnet build SmartBar.slnx

# Run API (dev: https://localhost:5001, http://localhost:5000)
dotnet run --project src/SmartBar.API

# Run Admin dashboard (http://localhost:4200)
cd src/SmartBar.Admin && npm install && npm start
```

## Database

PostgreSQL via EF Core (Npgsql provider). Store dates in UTC. Connection string key `SmartBarDb` (`SmartBar.Shared/Services.cs`). `dotnet-ef` is a local tool: run `dotnet tool restore` once. All `DateTime` values are stored as UTC by a global converter (`Infrastructure/Data/Converters`).

```bash
# Add migration (run from repo root)
dotnet ef migrations add <Name> --project src/SmartBar.Infrastructure --startup-project src/SmartBar.API

# Apply migrations
dotnet ef database update --project src/SmartBar.Infrastructure --startup-project src/SmartBar.API
```

In development, `ApplicationDbContextInitialiser` applies migrations on startup (`MigrateAsync`), then seeds an admin user (`admin@localhost` / `Administrator1!`) and the Administrator role.

## Tests

```bash
dotnet test tests/SmartBar.Domain.Tests                  # domain unit tests
dotnet test tests/SmartBar.Application.Tests             # validators/handlers unit tests
dotnet test tests/SmartBar.Application.IntegrationTests  # integration tests (PostgreSQL via Testcontainers: Docker must be running)
cd src/SmartBar.Admin && npm test                        # Angular (Vitest)
```

## Architecture

Clean Architecture with CQRS via a **custom mediator** (no MediatR, see `MEDIATOR.md`). .NET 10.0, nullable reference types and implicit usings enabled throughout.

**Layers (dependency flows inward):**
- **SmartBar.Domain** — Entities, base classes, constants. No dependencies.
- **SmartBar.Application** — Interfaces, models, validation (FluentValidation), command/query dispatch (custom mediator in `Application/Common/Mediator`). References Domain.
- **SmartBar.Infrastructure** — EF Core DbContext (inherits IdentityDbContext), identity services, bearer token + refresh token auth, interceptors. References Application + Shared.
- **SmartBar.API** — ASP.NET Core controllers entry point. References Application + Infrastructure.
- **SmartBar.Shared** — Shared constants (e.g., connection string keys).
- **SmartBar.Admin** — Angular 21 + Tailwind CSS. Single web client: POS (cashier screen) + admin. Must be responsive (tablet/phone fallback during power outages).

**Deployment:** API + PostgreSQL + Angular hosted on a VPS (Docker Compose), must stay deployable on a local mini PC later. No MAUI app, no offline mode, no sync (internet required). No pre-accounting (`LedgerEntry` removed): reports read business tables directly.

**Modules** (`Features/<Module>/` in Domain and Application): Catalog, Customers, Sales, CustomerCredits, Stock, Purchasing, Expenses, HR, CashRegister, Reporting. See `docs/BOUNDED_CONTEXT.md`. No `RestaurantTable` entity: a table is just `Order.Label`.

## Key Conventions

- **Domain entities use factory pattern**: private constructors, static `Create()` methods, `Update()` for mutations (see `Category` entity).
- **Guard clauses**: Use `Ardalis.GuardClauses` for argument validation.
- **Auditing**: `BaseAuditableEntity` fields (Created, CreatedBy, LastModified, LastModifiedBy) are auto-populated by `AuditableEntityInterceptor` on SaveChanges.
- **Do not duplicate audit fields**: if an entity already inherits from `BaseAuditableEntity` / `AggregateRoot`, do not add parallel fields like `CreatedByUserId`, `LastModifiedByUserId`, etc. Reuse the built-in audit fields unless there is an explicit, documented business need for a separate concept.
- **Result pattern**: `Application/Common/Models/Result.cs` for operation outcomes instead of throwing exceptions.
- **EF Core configurations**: Fluent API in `Infrastructure/Data/Configurations/` using `IEntityTypeConfiguration<T>`, auto-discovered via `ApplyConfigurationsFromAssembly`.
- **DI registration**: Infrastructure services registered in `Infrastructure/DependencyInjection.cs` via `AddInfrastructureServices()` extension method.
- **Identity**: ASP.NET Core Identity with custom `ApplicationUser` (FirstName, LastName). Bearer token auth. Roles defined in `Domain/Constants/Roles.cs`.
- **Data access strategy**: Simple, single-use queries go directly through `IApplicationDbContext`. Complex or reusable queries should be isolated in a dedicated Repository. Do NOT create repository interfaces for simple CRUD — that creates unnecessary abstractions. Only create a repository when the query logic is complex or reusable.
- **English Convention**: always use english
