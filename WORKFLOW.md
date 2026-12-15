# Feature Development Workflow

Steps to follow for each new feature, from Domain to API.

## 1. Domain — Entity

- Create entity in `src/SmartBar.Domain/Features/<Module>/Entities/`
- Inherit from `BaseAuditableEntity`
- Private constructor + static `Create()` factory + `Update()` method
- Validate arguments with `ArgumentException.ThrowIfNullOrWhiteSpace`

## 2. Infrastructure — Persistence

- Add `DbSet<T>` in `IApplicationDbContext` (Application/Common/Interfaces)
- Add `DbSet<T>` in `ApplicationDbContext` (Infrastructure/Data)
- Create EF Core configuration in `Infrastructure/Data/Configurations/` (`IEntityTypeConfiguration<T>`)
- Generate migration: `dotnet ef migrations add <Name> --project src/SmartBar.Infrastructure --startup-project src/SmartBar.API`

## 3. Application — Vertical Slices (Features)

Structure: `src/SmartBar.Application/Features/<FeatureGroup>/<Entity>/`

### a) DTOs (records with manual mapping via extension methods)

- `XDto` — for lists (essential fields only)
- `XDetailDto` — for detail view (includes audit fields)

### b) Commands (each in its own folder)

- `CreateX/` → Command record (`IRequest<Guid>`) + Handler + Validator
- `UpdateX/` → Command record (`IRequest`) + Handler + Validator
- `DeleteX/` → Command record (`IRequest`) + Handler

### c) Queries (each in its own folder)

- `GetAll/` → Query + Handler
- `GetById/` → Query + Handler

## 4. API — Controller

- Create controller in `src/SmartBar.API/Controllers/`
- `[ApiController]` + `[Route("api/[controller]")]`
- Primary constructor with `ISender`
- One endpoint per use case (GET, POST, PUT, DELETE)

## 5. Build + Test

```bash
dotnet build SmartBar.slnx

dotnet ef database update --project src/SmartBar.Infrastructure --startup-project src/SmartBar.API
```
