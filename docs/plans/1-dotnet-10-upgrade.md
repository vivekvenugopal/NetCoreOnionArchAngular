# Issue 1: Upgrade the backend application to .NET 10

## Requirement
Move all 8 projects in `Server/Demo.sln` to `net10.0`, without changing how the API behaves for the UI.

Acceptance criteria:
1. Every `.csproj` targets `net10.0`.
2. `dotnet build Server/Demo.sln` gives 0 errors and 0 new warnings. The old build cannot be run here, so "new" means any NU, CS, CA or ASPDEPR warning. Existing warnings unrelated to the upgrade are listed, not hidden.
3. `dotnet test Server/Demo.sln` passes, including the new tests below.
4. JSON names, error bodies, routes and status codes are unchanged.
5. `[Authorize]` is still enforced. The set of routes that need a login is unchanged.
6. No known vulnerable packages, including indirect ones.
7. No changes under `UI/`. The API still listens on http://localhost:5000.

## API contract
Frozen. In `Demo.APIModel`, only `using` lines and package references may change.
- Employee: `Id, EmployeeId, FirstName, LastName, Email, DOJ, Address, DOB, Skills`
- Skill: `Id, Technology, StartDate, EndDate`
- `GetEmployeesForAccount` in `EmployeeController` is private, so it is not a route. Leave it alone.

## Packages
Versions were checked on nuget.org on 2026-12-12. Use the newest stable 10.0.x patch if one of these does not resolve.

| Project | Change |
|---|---|
| Demo.Common | `Microsoft.Extensions.Configuration.Binder`, `.Json`, `.FileExtensions` 10.0.16; `NLog.Extensions.Logging` 6.3.0 |
| Demo.APIModel | Remove `Microsoft.AspNetCore.Mvc`; add `Newtonsoft.Json` 13.0.4 |
| Demo.DAL | Replace `MySql.Data.EntityFrameworkCore` with `MySql.EntityFrameworkCore` 10.0.12; `Microsoft.EntityFrameworkCore.Design` 10.0.16 |
| Demo.Business | `System.IdentityModel.Tokens.Jwt` and `Microsoft.IdentityModel.Tokens` 8.25.0; replace `Microsoft.Windows.Compatibility` with `System.DirectoryServices.AccountManagement` 10.0.16 |
| Demo.API | Remove `Microsoft.AspNetCore.App`, `Razor.Design`, `EntityFrameworkCore.Tools.DotNet` and the two `Extensions.Configuration` references; add `Microsoft.AspNetCore.Authentication.JwtBearer` and `Microsoft.AspNetCore.Mvc.NewtonsoftJson` 10.0.16; `NetCore.AutoRegisterDi` 2.2.1 |
| Migrations | `Microsoft.EntityFrameworkCore.Design` 10.0.16 |
| Demo.Test | `MSTest` 4.5.3, matching `Microsoft.NET.Test.Sdk`, `Microsoft.AspNetCore.Mvc.Testing` 10.0.16, `NSubstitute` 6.2.0 |

The token packages bring in `Microsoft.Bcl.Cryptography` 10.0.2, which has a known high-severity vulnerability (GHSA-jhxf-6qff-p2jg). If it is still resolved, reference a patched version directly. Do not suppress the warning.

Pomelo was rejected: its newest stable release supports only EF Core 9.

## Backend changes
Build each project on its own as it is converted. The whole solution builds only once all are done.

1. **Demo.Model, Demo.Common, Demo.APIModel.** Change the target and packages. Remove the unused `using Microsoft.AspNetCore.Mvc;` lines that stop compiling.
2. **Demo.DAL.** Change the target and packages. `UseMySQL` still exists, so no other change is expected.
3. **Demo.Business.**
   - `EFIncludeAllExtension.cs`: replace the removed `FindInverse()` and `GetTargetType()` with `Inverse` and `TargetEntityType`. Keep the logic the same.
   - `AuthenticationService.cs`: guard the Active Directory code with `OperatingSystem.IsWindows()`, and throw `PlatformNotSupportedException` elsewhere. Keep the existing early return in `GetADUserDetails`.
   - `EmployeeService.UpdateEmployee` deletes skills while looping over them. Check that this still works, and fix it minimally only if it does not.
4. **Demo.API.**
   - `Program.cs`: use `Host.CreateDefaultBuilder` with `ConfigureWebHostDefaults`, in a method named `CreateHostBuilder`. Keep the `Startup` class.
   - `Startup.cs` services: `AddControllers().AddNewtonsoftJson(...)` with `DefaultContractResolver`. Without it the JSON names change and the UI breaks.
   - `Startup.cs` pipeline, in this order: `ExceptionMiddleware`, HSTS and HTTPS redirection outside Development, `UseRouting`, `UseCors`, `UseAuthentication`, `UseAuthorization`, `MapControllers`.
   - Replace `IHostingEnvironment` with `IWebHostEnvironment`, including in `ExceptionMiddleware`.
   - `SetUserInfo` reads the user ID from `Identity.Name`. Confirm that this still works with the newer token handler.
5. **Signing key.** The new token library rejects HS256 keys shorter than 32 bytes when a token is created (error IDX10720, confirmed by testing).
   - Remove the `SecretKey` value from both `Demo.API` `appsettings` files, leaving it empty.
   - Supply it through the environment variable `AppSettings__TokenOptions__SecretKey`.
   - At startup, stop with a clear message if it is missing or shorter than 32 bytes. Never print the key.
6. **Migrations.** Change the target and packages.
   - Do not add migrations, and do not edit existing ones except as follows. The new provider ignores the old `MySQL:AutoIncrement` annotation, so a new database would get no automatic IDs. Add the provider's current identity annotation to the five `Id` columns in `InitialMigration`, keeping the old one. Databases that have already run the migration are not affected.
   - The seed data uses `DateTime.Now`, so newer EF Core always sees pending changes and `dotnet ef database update` would fail. Ignore `RelationalEventId.PendingModelChangesWarning` in `DemoDbContextFactory` only, with a comment explaining why.
   - Install `dotnet-ef` 10.x in a temporary folder outside the repository, and generate the idempotent script there. Review the tables, column types, auto-increment and seed rows. Never connect to a database.
7. **Repository files.** Add a root `global.json` with SDK `10.0.100` and `rollForward: latestFeature`. Update the versions in `README.md`, `CLAUDE.md` files and setup steps, including the signing key and the .NET 10 runtime requirement. There are no Docker or hosting files to change.

## UI changes
None.

## Tests
There is no baseline, so expected results come from the current code and the UI models. Treat a failure as a possible regression before changing the test. Use fake settings in a test-owned `appsettings.json`, never the real values. No database is needed.

- **JSON contract (over HTTP, with faked services):** exact Employee and Skill property names, `DOJ` in both directions, date format, the 400, 422 and 500 error bodies, and integer bodies for `ActivateUser` and `DeActivateUser`.
- **Authorization:** 401 without a token on every protected route, routes that need no login still work, and a bad signature, issuer or audience is rejected. An expired token gives 401 with `TOKEN_EXPIRED`. A token from `GenerateToken` is accepted and gives the right user ID. CORS preflight works without a token.
- **Services (mocked):** the main success and failure paths of `EmployeeService`, `UserService` and `AuthenticationService`, including adding and removing skills. Check password hashes against an independently computed value so that stored passwords keep working.
- **EF without a connection:** include paths per entity, and `ToQueryString()` on the repository query shapes to show they still translate to SQL.
- **Startup:** a missing or short signing key stops the app with a clear message.

## Security
`security-reviewer` is needed: the change affects tokens, the login pipeline, configuration and packages.

## Dependencies and risks
- No comparison with the old version is possible on this machine.
- Nothing runs against a real MySQL database. The new driver, its SSL defaults, migrations and performance need checking by hand before any release.
- Every environment needs the .NET 10 runtime and a new signing key. Existing logins end when the key changes.
- `MySql.EntityFrameworkCore` is licensed under GPL-2.0 with Oracle's open-source exception. Check that this suits how the app is distributed.

## Out of scope
Existing bugs and refactoring that the upgrade does not require, new migrations, and any UI change.

## Decisions
Approved by the owner on 2026-12-12: stay on MySQL, use a new signing key from the environment, and use the defaults above. Also approved that day: a one-time exception to edit the committed `InitialMigration` so that new databases get automatic IDs.
