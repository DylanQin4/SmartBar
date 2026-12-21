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

In development, `ApplicationDbContextInitialiser` applies migrations on startup (`MigrateAsync`). In every environment it then creates the first administrator if no user exists (see Authentication).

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
- **SmartBar.Infrastructure** — EF Core DbContext (inherits IdentityDbContext), Identity credentials, opaque server-side sessions, interceptors. References Application + Shared.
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
- **Identity**: see Authentication and authorization below.
- **Data access strategy**: Simple, single-use queries go directly through `IApplicationDbContext`. Complex or reusable queries should be isolated in a dedicated Repository. Do NOT create repository interfaces for simple CRUD — that creates unnecessary abstractions. Only create a repository when the query logic is complex or reusable.
- **English Convention**: always use english

## Authentication and authorization

- **Two user classes**: the domain `User` (`Domain/Features/Users`: user name, names, `UserRoles` flags, `IsActive`) carries everything the business needs. `Infrastructure/Identity/ApplicationUser` (ASP.NET Identity) holds only the credentials, with the **same Id** (`ApplicationUser.Id == User.Id.ToString()`). Identity role tables are not used: roles live on `User.Roles`.
- **Roles**: `Administrator`, `Cashier`, `StockManager` (no Manager). A cashier has no other role unless they are an administrator; an administrator may also be cashier and/or stock manager (`User.SetRoles`).
- **Passwords**: Identity `PasswordHasher` V3 (PBKDF2-HMAC-SHA512, random 128-bit salt per password, 220 000 iterations, set in `AddIdentityCredentials`). Lockout: 20 failures → 5 min (`LockoutPolicy`; tolerant on purpose because Cloudflare filters login attempts upstream, so an attacker can hardly lock an account); failed approvals and wrong current passwords on a password change count too. Unknown or inactive users still go through a dummy hash (`SimulatePasswordCheckAsync`) so response time does not reveal user names.
- **Sessions are opaque and server-side**: login returns the cookie `sb_session` (HttpOnly, Secure, SameSite=Strict) holding 32 random bytes; only its SHA-256 hash is stored in `UserSessions`. `SessionAuthenticationHandler` rebuilds the principal from the database on every request, so the cookie carries no claims and deactivation, role changes, password resets and logout take effect immediately. Idle timeout 3 h, absolute lifetime 18 h (`SessionToken`). Rows are never deleted on logout or expiry (only `EndedAt` is set, and every check filters on it); `SessionCleanupService` (a `BackgroundService`, at startup then daily) deletes sessions expired more than 30 days ago.
- **Single cashier**: a cashier-only user cannot log in while another cashier-only user has an active session (409); the same cashier may use several devices. Administrators (even with the Cashier role) are never blocked and never block. The check runs under `pg_advisory_xact_lock` in `SessionService.StartAsync` so concurrent logins cannot both pass. An administrator can end a session (`DELETE /api/users/sessions/{id}`).
- **Authorization**: the fallback policy requires an authenticated user on every endpoint; only `POST /api/auth/login` is anonymous. Role attributes use `API/Services/AuthorizationRoles` (Settings writes and users: Administrator; catalog and purchasing writes: Administrator or StockManager; the whole till and the orders (sales, payments), reads included: Administrator or Cashier).
- **Last administrator**: deactivating a user or removing the Administrator role runs under `IExclusiveLock` (`ExclusiveLockKey.Administrators`, a `pg_advisory_xact_lock` held until commit), so two administrators cannot remove each other at the same time.
- **Sensitive actions (§17)**: handlers call `IApprovalService.ApproveAsync(ApprovalCredentials?)`. An administrator approves themself; anyone else must send an administrator's user name and password in the request (`Approval`), otherwise 403. Used by closing the till (`CashSession.ClosedApprovedBy`) and removing an order line. Call `ApproveAsync` before changing any tracked entity: checking the password saves the failed-attempt counter through the same context, which would also save those changes.
- **Rate limiting**: policy `authentication` (fixed window per client IP, `RateLimiting:Authentication:PermitLimit`, default 10/min) on login, password changes and endpoints that carry an approval. Production sits behind a Cloudflare Tunnel: set `ReverseProxy:Enabled` and `ReverseProxy:TrustedNetworks` (the Docker subnet of `cloudflared`) so the client IP comes from `CF-Connecting-IP` (`API/Services/ReverseProxy.cs`, `UseForwardedHeaders` first in the pipeline); the header is ignored from any other address. Setup steps: `docs/CLOUDFLARE.md`.
- **First administrator**: created at startup when no user exists. Development: `admin` / `Administrator1!`; other environments: `Bootstrap:Admin:UserName` and `Bootstrap:Admin:Password` (environment variables), otherwise nothing is created. Outside Development, migrations are not applied at startup: if the database is unreachable or not migrated, the seeding retries 6 times every 5 s, logs an error and the API starts anyway.
- **Tests**: API tests use `ApiFactory` (`WebApplicationFactory<Program>`, environment `Testing`, one PostgreSQL database per test); each `NewDevice()` client has its own cookie jar.

## Transactions and concurrency

- **Unit of work**: a handler only changes tracked entities and ends with **one** `SaveChangesAsync`. Nothing is written before it, so a validation, business rule or approval failure leaves the database untouched. No `BeginTransaction` in handlers: use `IExclusiveLock` (transaction holding an advisory lock) or `ITransactionRunner` when the writes cannot be one save.
- **One transaction per save**: EF wraps `SaveChangesAsync` in a transaction; `ApplicationDbContext` opens its own when stock snapshots are applied. On any error the transaction is disposed without commit, so PostgreSQL rolls back.
- **Constraint violations**: `DatabaseErrors` maps 23505 (unique) and 23503 (foreign key) to `ConflictException` (409) naming the entity and field; other database errors stay 500. Validators still check uniqueness for a clean 400; the index decides races.
- **Optimistic concurrency**: `xmin` row version (`uint Version` + `IsRowVersion()`) only on entities that carry money or a state change: `Order`, `CashSession`, `PurchaseOrder` (later the credit invoice). A concurrent save fails with `DbUpdateConcurrencyException` (409). Not on the catalog or the settings: a concurrent edit only overwrites a name, a price or the night window, visible and fixable, so last write wins.
- **Owned entities**: `OwnedEntities` marks the owner modified when an owned entity (product unit, `Money`) is added, changed or removed, so its audit fields apply (`SetProductUnits`) and, on a versioned owner, its `xmin` check.
- **Cancelling a purchase** takes its received stock back out: one `StockMovement(Purchase, Out)` per product, referencing the order, without cost. The sale cost (last purchase cost in `CloseOrder`) skips purchases that were taken back out.
- **Known limit**: changing a product's base unit (only allowed without history) is not serialized against a purchase or sale saved in the same instant. Accepted: rare, and corrected by an inventory.
- **Writes outside a single save**: `UserManager` saves on its own and `ISessionService.EndAllAsync` is an `ExecuteUpdate`. Run them in `ITransactionRunner` (joins the current transaction, e.g. the one of `IExclusiveLock`): a password reset or change, and ending the sessions, commit together or not at all. A password is replaced in one update of the account (`IIdentityService.SetPasswordAsync`/`ResetPasswordAsync`), never removed then added; a concurrent change of the same account → 409. Creating a user saves the profile and the credentials in the single save `UserManager.CreateAsync` makes.
- **Password checks** (`CheckPasswordAsync`, `ApproveAsync`) stay outside a transaction that may roll back: the failed-attempt counter must be committed, or lockout could be bypassed.
- **Sequences** (`PRD-`, `CMD-` numbers) are not transactional: a rolled-back creation leaves a gap, never a duplicate.
- **Retries**: `EnableRetryOnFailure` is not enabled. If it ever is, wrap explicit transactions (`DatabaseExclusiveLock`, the stock snapshot) in `Database.CreateExecutionStrategy()`.
- **Tests**: every write handler needs a rollback test (failure → nothing written, checked from a new context) and a race test. `BeforeSaveInterceptor` runs another request just before a save to reproduce a check-then-write race deterministically. `FailingCommandInterceptor` fails a chosen SQL command to check that a multi-step write rolls back.

## Code comments

Do not add comments to code unless it is genuinely unclear or needs context that the code cannot express. Put design context in this file instead.

## Working conventions

- **Running tests**: `MSBUILDDISABLENODEREUSE=1 dotnet test SmartBar.slnx --disable-build-servers > <file>` then grep `Passed!|Failed!| error ` (the output is large; without these flags the build server can keep the shell hanging).
- **Model changes**: every entity/configuration change needs its migration, then `dotnet ef migrations has-pending-model-changes ...` must be clean (`MigrateAsync` refuses pending changes, and the test template database is built from the migrations).
- **Integration tests**: inherit `IntegrationTestBase` (one PostgreSQL database per test, copied from a migrated template; `Database.CreateContext()`, `User`, `Numbers(ctx)`, `Approved()` for a substituted `IApprovalService`, `IdentityScope()` for credentials). Inside it `User` is the `IUser` property: alias the domain entity (`using UserAccount = SmartBar.Domain.Features.Users.Entities.User;`). HTTP tests use `ApiFactory` (`CreateUserAsync`, `LoggedInAsync`, `NewDevice()`).
- **API contract**: enums are serialized as numbers (no `JsonStringEnumConverter`), e.g. `UserRoles.Cashier = 2`. User names: 3–50 chars `[a-z0-9._-]`, normalized to lower case.
- **Secrets in requests**: a command carrying a password or `ApprovalCredentials` must implement `ISensitiveRequest` (logged as `[redacted]`); `RequestLogTests` fails otherwise.
- **Adding a sensitive action (§17)**: add `ApprovalCredentials? Approval` to the command, call `IApprovalService.ApproveAsync` in the handler, mark it `ISensitiveRequest`, put `[EnableRateLimiting(RateLimitPolicies.Authentication)]` on the endpoint. Still to wire: line price change, inventory adjustment (credit write-off is administrator only).
- **Cross-module writes**: money goes through `ICashRegister.RecordAsync` (open session required), stock through `IStockService` only, in the caller's transaction (single `SaveChangesAsync`). Serialize check-then-write races with `IExclusiveLock` (`pg_advisory_xact_lock`) or an optimistic `xmin` token, as done for the till and the last administrator.
- **Roadmap and next step**: `docs/TASKS.md` (step order, what is in progress, detailed plans).
- **Git**: branch from `develop` as `features/<module>`; categorized commits (`feat`/`fix`/`refactor`/`chore`/`test`/`docs`, scope = module), each building and passing tests on its own; no `Co-Authored-By` trailer; PR to `develop`. `docs/` and `CLAUDE.md` are git-ignored, `AGENTS.md` is tracked: keep `AGENTS.md` and `CLAUDE.md` in sync.
