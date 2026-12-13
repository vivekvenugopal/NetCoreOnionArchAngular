# Backend

ASP.NET Core Web API, EF Core and PostgreSQL in an onion architecture. All projects target .NET 10 (`net10.0`). The SDK is pinned in the root `global.json`.

## Commands
Run from the repository root.
- Build: `dotnet build Server/Demo.sln`
- Test: `dotnet test Server/Demo.sln`. This needs the .NET 10 runtime.
- Run: `dotnet run --project Demo.API` from `Server/`. It serves http://localhost:5000 and needs PostgreSQL, and the environment variable `AppSettings__TokenOptions__SecretKey` set to a random value of at least 32 characters (the API refuses to start otherwise; never commit the value).

The connection string and CORS origins are read from `appsettings.json` only. `appsettings.Development.json` does not override them (see `ApplicationManagement.cs`).

## Where code goes
| Code | Location |
|---|---|
| Entities, derived from `ModelBase` | `Demo.Model` |
| DbContext and entity configuration | `Demo.DAL` |
| EF Core migrations | `Migrations` |
| Service interface and class | `Demo.Business/Service/<Feature>` |
| Request and response models | `Demo.APIModel/<Feature>` |
| Controllers, derived from `BaseController` | `Demo.API/Controllers/<Feature>` |
| Shared helpers, logging, errors | `Demo.Common` |
| Unit tests | `Demo.Test`, mirroring the source folders |

- Keep controllers thin. Business rules belong in services.
- Access data through `IRepository<T>` and `IUnitOfWork`, not the DbContext directly.
- Classes whose names end in `Service` are registered automatically through their interfaces.
- Never return entities from controllers. Map them to API models.
- Report broken business rules with `DemoAPIException`.

## Security
- `BaseController` requires a logged-in user. Use `[AllowAnonymous]` only when the plan calls for it, and check roles on administrative actions.
- Never hardcode or log secrets, passwords or tokens.
- Do not add uses of the static `UserStateManagement` without flagging them: its values are shared between simultaneous requests.

## Database
Create migrations for model changes, and review the generated code for data loss. Do not edit a migration that has already been committed. Do not run `dotnet ef database update` or drop a database unless the task says to.

## Tests
- Use MSTest in `Demo.Test`, with the repositories, unit of work and logger mocked.
- Name tests `Method_Scenario_ExpectedResult`.
- Test the requirement, not the implementation. Cover success, failure and edge cases.
- For a bug fix, write the failing test first and watch it fail.
