# SmartBar — POS for Grocery-Bars in Madagascar

## About

SmartBar is a Point of Sale (POS) system built from firsthand experience running a family-owned grocery-bar in Madagascar. It was created to solve real, everyday problems that generic POS software simply doesn't address:

- **Local Credit (Trosa)** — Unpaid orders become credit invoices per customer, repaid in strict FIFO; invoices can be written off as losses.
- **Alcohol sold by the pour** — Arbitrary amounts (e.g. 1,300 Ar of rum) converted to ml from a per-product "pour bottle price"; separate pools for sealed vs. open bottles.
- **Untracked internal consumption** — Every internal withdrawal (owner, children, friends, employees) is categorized and valued.
- **Cash register discrepancies** — Every cash flow is traced; expected vs. counted cash computed at closing.
- **Profitability** — Simplified profit report built directly from sales, purchases, expenses and payroll.
- **Cigarette unit management** — Bought by the pack, sold by the pack or by the piece; stock tracked per piece.
- **Bottle deposits** — Deposits charged as separate lines, refunded on return, tracked globally.
- **Labelled orders** — Every order has a free label ("Table 2", "Red car"); several orders can share a label.
- **Night pricing** — Night price suggested automatically based on the time a line is added; manual override with validation.
- **Supplier management** — Partially or fully paid purchases, supplier debts, purchase price history.
- **Employee payroll and advances** — Monthly salary, advances and deducted consumption.
- **Breakage** — Penalty line on the invoice plus a dedicated stock movement.
- **Alerts** — Low/negative stock, unpaid credit, supplier debts, cash variance.
- **Audit trail** and **sensitive action validation** (password or QR code).
- **Any device** — Web app usable on PC, tablet or phone; hosted on a VPS.

## Architecture

SmartBar follows **Clean Architecture** with CQRS via a custom mediator (no MediatR).

```
[Cashier PC]  [Tablet]  [Phone]  [Admin PC]
        └────────── browser (HTTPS) ──────┘
                         │
              ┌──────────▼──────────────┐
              │ VPS (Docker Compose)    │
              │ SmartBar.API + Angular  │
              │ PostgreSQL              │
              └─────────────────────────┘

SmartBar.API → SmartBar.Application → SmartBar.Domain
SmartBar.Infrastructure (EF Core, Identity) → SmartBar.Application
```

### Tech Stack

| Layer | Technology |
|---|---|
| API | ASP.NET Core (.NET 10.0) |
| Domain / Application | Custom mediator, FluentValidation, Ardalis.GuardClauses |
| Database | PostgreSQL, EF Core (Npgsql) |
| Auth | ASP.NET Core Identity, bearer + refresh tokens |
| Web client (POS + admin) | Angular 21, Tailwind CSS |

## Getting Started

### Prerequisites

- .NET 10.0 SDK
- PostgreSQL (local or Docker)
- Node.js (for Admin dashboard)

### Run

```bash
# Build
dotnet build SmartBar.slnx

# API (https://localhost:5001)
dotnet run --project src/SmartBar.API

# Admin dashboard (http://localhost:4200)
cd src/SmartBar.Admin && npm install && npm start
```

In development, migrations are applied automatically on API startup (`MigrateAsync`) with a seeded admin account (`admin@localhost` / `Administrator1!`).

### Tests

```bash
# Run all tests
dotnet test

# Run by project
dotnet test tests/SmartBar.Domain.Tests              # Unit tests (domain logic)
dotnet test tests/SmartBar.Application.Tests          # Unit tests (validators, handlers — mocked DB)
dotnet test tests/SmartBar.Application.IntegrationTests  # Integration tests (PostgreSQL via Testcontainers, Docker requis)

# Admin UI tests
cd src/SmartBar.Admin && npm test
```

### Database Migrations

```bash
# Add a new migration
dotnet ef migrations add <MigrationName> --project src/SmartBar.Infrastructure --startup-project src/SmartBar.API

# Apply pending migrations manually
dotnet ef database update --project src/SmartBar.Infrastructure --startup-project src/SmartBar.API

# Revert to a specific migration
dotnet ef database update <MigrationName> --project src/SmartBar.Infrastructure --startup-project src/SmartBar.API
```

## License

This project is licensed under the [Business Source License 1.1](LICENSE).

- Personal and educational use permitted
- Commercial use reserved to the author
- No open-source conversion date defined at this time