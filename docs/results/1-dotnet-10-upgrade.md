# Results for issue 1: Upgrade the backend application to .NET 10

Plan: [docs/plans/1-dotnet-10-upgrade.md](../plans/1-dotnet-10-upgrade.md)

## Overall result
**Status: in review.** The upgrade and tests are finished, and both reviews passed. Nothing has been merged.

| Acceptance criterion | Result |
|---|---|
| All 8 projects target `net10.0` | Met |
| Build has no errors and no new warnings | Met: 0 errors, 2 warnings in code that was already there |
| All tests pass | Met: 94 of 94 |
| JSON, routes and status codes unchanged | Met as far as the tests cover. The code review found no regressions. |
| Login still required on protected routes | Met: tested on all 8 |
| No known vulnerable packages | Met |
| No changes under `UI/` | Met |
| No functional or performance regressions | **Not proven**, see below |

**Not verified**
- The old version could not be run on this machine, so there is no before-and-after comparison.
- Nothing has run against a real MySQL database, and performance was not measured.
- The Angular app has not been run against the upgraded API.

**Needed before a release**
- The latest .NET 10 runtime patch and a new signing key in every environment.
- A check against a real MySQL database.
- A check that the MySQL provider's GPL-2.0 licence suits how the app is distributed.

## Steps

### 1. Plan: `planner`, 2026-12-12
**Status:** done
- Chose `MySql.EntityFrameworkCore`, because Pomelo has no stable release for EF Core 10.
- The main session corrected two points: the signing key must now be at least 32 bytes, and an indirect package with a known vulnerability had to be updated.
- The owner approved the plan and its defaults.

### 2. Upgrade: `backend-developer`, 2026-12-12
**Status:** done
- Moved all projects and packages to .NET 10, and updated startup, routing and the login pipeline.
- The signing key now comes from an environment variable. The API refuses to start if it is missing or too short.
- Not in the plan: a small change in `RepositoryBase.cs`, because an EF Core method now returns a different type.
- **Problem found:** a database created from the existing migration would have had no automatic IDs.

### 3. Automatic IDs: `backend-developer`, 2026-12-12 to 2026-12-13
**Status:** done, after a delay of about 12 hours caused by a connection failure
- The owner approved a one-time edit to `InitialMigration`.
- The generated SQL now has `AUTO_INCREMENT` on all five tables and is otherwise unchanged.
- The run ended before any tests were written, so they moved to a separate run.

### 4. Tests: `backend-developer`, 2026-12-13
**Status:** done
- Wrote 92 tests. The main session ran them again: 92 passed, 0 failed, 0 skipped.

| Area | Tests |
|---|---|
| Login and access | 27 |
| JSON contract | 17 |
| Services | 27 |
| Database queries | 12 |
| Startup key checks | 6 |
| Migration SQL | 3 |

- Removing the login check, the JSON naming or the ID fix made tests fail each time. All three were restored.
- The expired-token test runs on a real local web server, because the in-memory test server crashed on it. The code review could not confirm the cause.

### 5. Code review: `code-reviewer`, 2026-12-13
**Status:** done, approved with no blockers
- Ran the build, the tests and the package check again, with the same results.
- Checked separately, using an in-memory database, that updating an employee's skills still works.

| Minor note | Outcome |
|---|---|
| A comment in `Migrations/Program.cs` was out of date | Corrected by the main session |
| The expired-token reply is written in a fragile way. The old version did the same, and it works. | Left as it is |
| The body of the automatic reply to malformed requests may differ slightly from the old version, and is not tested | Left as it is. Not checked whether the UI uses it. |

### 6. Security review: `security-reviewer`, 2026-12-13
**Status:** done, passed
- No critical, high or medium problems were introduced.
- The same routes need a login as before, token checks are unchanged, and no known vulnerable packages were found.
- The new MySQL driver keeps the same connection security defaults as the old one.
- Low-severity points were reported privately. Those introduced by this change were fixed in step 7.

### 7. Review fixes: main session, 2026-12-13
**Status:** done
- The API now also rejects signing keys that contain spaces or non-ASCII characters. Two tests were added. They failed before the fix and pass now.
- Small corrections to test data, the plan and the README, which now has a command for creating a key.
- Final check: 0 build errors, the same 2 existing warnings, and 94 of 94 tests passed. The real API started and refused a request without a login.
- These fixes were tested, but the reviewers did not look at them again.

## Found along the way
Existing problems, not caused by the upgrade and not fixed here. Not yet confirmed; each needs its own issue.
- Adding an employee without a skills list causes an error.
- Registering a non-internal user does nothing and reports no error.
- Passwords are processed differently when they are set and when they are checked.
- `dotnet ef migrations script --idempotent` produces SQL that MySQL does not accept. Use the script without that option, or `dotnet ef database update`.
