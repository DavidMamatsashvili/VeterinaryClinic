---
paths:
  - "**/*.cs"
  - "**/*.csproj"
  - "**/*.sln"
  - "**/*.slnx"
---

# Backend Rules (C# / ASP.NET Core Web API)

## Architecture

The Repository Pattern with interfaces and dependency injection is mandatory. There is one API project; layers are folders in `backend/src/VeterinaryClinic.Api/`.

| Folder | Holds |
|---|---|
| `Domain/` | Entities and enums. Depends on no other layer. |
| `Application/Interfaces/Repositories/` | Repository interfaces and `IUnitOfWork`. |
| `Application/Interfaces/Services/` | Service interfaces. |
| `Application/Services/` | Service implementations. |
| `Application/<Feature>/` | Records, results and settings used by those interfaces. |
| `Infrastructure/Repositories/` | Repository and unit-of-work implementations, using Entity Framework Core and `ClinicDbContext`. |
| `Infrastructure/Persistence/` | `ClinicDbContext`, `Configurations/` and `Migrations/`. |
| `Presentation/` | Controllers, request and response types, middleware, hosted services and authentication events. |

- Controllers depend on service interfaces only, never on repositories or `ClinicDbContext`.
- Services depend on repository interfaces, never on repository classes, `ClinicDbContext`, Entity Framework Core or SQL Server types.
- Business logic belongs in services. Controllers translate HTTP; repositories query and persist.
- Middleware, hosted services and authentication events also depend on interfaces.
- Register every repository and service against its interface, as Scoped unless there is a documented reason. Use constructor injection; resolve from a scope only where the framework leaves no constructor to use.
- `Program.cs` and the registration code are the composition root and may name concrete types.
- No generic repository. Give each repository the methods its services need, and do not create a second interface or repository for data that already has one.
- `ArchitectureTests` check the dependency and registration rules by signature; keep them passing.

## API

- Expose functionality as a REST API.
- Validate all input on the server.
- Deny access by default; every endpoint declares who may use it.
- Never accept appointment status, totals or balances from general create or update requests.

## Appointment lifecycle

- Only the state-transition service writes appointment status.
- Give every edge an explicit, documented guard.
- Evaluate the guard and write the status atomically, protected against concurrent changes.

## Data access

- Use Entity Framework Core unless there is a documented reason not to.
- Repositories do not call `SaveChangesAsync`. The service commits through `IUnitOfWork`, which saves and provides transactions, so that changes made through several repositories are saved together.
- Database-specific locking stays inside a repository implementation, exposed as a method named for what it protects. `IUnitOfWork` is not a locking abstraction.
- `ExecuteUpdateAsync` and `ExecuteDeleteAsync` take effect immediately. When they belong with other writes, the service runs them in a unit-of-work transaction.
- Handle database-specific exceptions in Infrastructure and report them to services in application terms.
- Use asynchronous database calls, and pass the `CancellationToken` from controller to repository.
- Return entities or read models, not `IQueryable`. Load only what is needed and avoid repeat queries.
- Put entity mappings in `IEntityTypeConfiguration<T>` classes in `Infrastructure/Persistence/Configurations/`.
- Change the schema through versioned migrations, not by hand in SSMS.
- Never build SQL by concatenating input; parameterize it.
- Store and calculate money as `decimal`, with explicit precision on the database column. Never use `float` or `double`.
- Declare indexes on owner phone, chip number and pet name in migrations.
- Soft-delete owners and pets. No cascade may physically delete appointments or medical data.
- Write each audit entry in the same transaction as the change it records. The API must not edit audit entries.
