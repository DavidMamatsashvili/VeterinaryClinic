# Veterinary Clinic — Progress

Last updated: 2026-12-30

## Current state

- Planning: the plan in `context/PLAN.md` is implemented. Decisions after the final review are in its §3.5.
- Implementation: **INC-01 to INC-21, INC-03A and the final-review fixes completed.**
- Git: baseline commit `655cf58` on `master`, pushed to GitHub (2026-12-29, user decision; it replaces the earlier local-only decision). Orchestrator work is on `feature/autonomous-orchestrator`, not pushed. Earlier entries below describe the repository before this.
- Task 4 (autonomous orchestrator): agents, command, hooks and the `generate-changelog` skill are set up. INC-21 was run through it as the demonstration (2026-12-30): implementation completed on attempt 1, the review and test gates passed, and it was committed as `744e83c`. The orchestrator's final report was not delivered; these results are from its run log and Git. The cause, the guard refusing `SubagentHandback`, was fixed in `8dc351d` and checked with `--check`; no full run has completed since.
- Clean checkout (2026-12-30, `eae0ba6`): passed. A fresh clone built, migrated a new database and started; 408 backend, 94 frontend and 18 orchestrator tests, format, lint, 13 end-to-end checks and 15 smoke checks passed. Database and first-administrator settings came from environment variables.
- Tests (2026-12-30, INC-21 run): build, 408 backend tests, format check, 94 frontend tests, lint, production build and the 13-check end-to-end run all passed. The earlier Stage 2 checkpoint (2026-12-29) had 88 frontend tests.
- Task 3 (agents, MCP, QA): **in progress, not complete**. BUG-002 to BUG-008 verified, BUG-001 open, no refactoring applied, no final verification. See `context/TASK3.md`.
- Database: the `SQLEXPRESS` connection with Windows authentication works (R-11 checked). The development database `VeterinaryClinic` has all twelve migrations applied; on 2026-12-29 it held 2 employees, 2 owners and 3 appointments. The statement in `context/PLAN.md` §2 that the connection is untested is now out of date.

## Increment status

| ID | Title | Status |
|---|---|---|
| INC-01 | Project foundation | completed |
| INC-02 | Authentication and role-based access | completed |
| INC-03 | Employee management | completed |
| INC-03A | Backend architecture refactoring | completed |
| INC-04 | Owner management | completed |
| INC-05 | Pet management | completed |
| INC-06 | Search | completed |
| INC-07 | Service and medication catalogs | completed |
| INC-08 | Appointment booking and appointment table | completed |
| INC-09 | State machine up to Ready, with status audit | completed |
| INC-10 | Clinical record entry | completed |
| INC-11 | Medical history and visit timeline | completed |
| INC-12 | Line items, totals and amount audit | completed |
| INC-13 | Prescriptions | completed |
| INC-14 | Payments and balance | completed |
| INC-15 | Paid and Closed transitions | completed |
| INC-16 | Invoice | completed |
| INC-17 | Administrator status rollback | completed |
| INC-18 | Appointment attachments | completed |
| INC-19 | Pet photos | completed |
| INC-20 | Vaccinations | completed |
| INC-21 | Appointment list shows only results for the selected filters (BUG-008) | completed |

## Waiting on the user

- Task 3: review of the Stage 2 checkpoint and approval of the next stage (`context/TASK3.md`).
- Whether a veterinarian should still open their own cancelled visit (`context/qa/QA_REPORT.md`).

## Deferred authentication work

- Employees cannot change their own password, so the administrator knows each one they set.
- Before deployment: HTTPS, HSTS and security headers, persistent Data Protection keys, and a global error handler.

## Verified outcomes

### INC-01 — Project foundation (completed 2026-12-28)

**Work performed**

- Initialised the Git repository at the project root and added ignore rules.
- `backend/`: solution, ASP.NET Core Web API project (.NET 10), EF Core with SQL Server, empty `InitialCreate` migration, local `dotnet-ef` 10.0.16 tool manifest, anonymous `/api/health` endpoint with a database check, xUnit test project.
- `frontend/`: React + TypeScript + Vite shell that shows the health result, `/api` forwarding configured by `BACKEND_URL`, Vitest.
- Setup instructions in `README.md`; verified commands in `CLAUDE.md`; test frameworks and frontend test patterns in the rules.

**Dependencies added**

| Package | Reason |
|---|---|
| `Microsoft.EntityFrameworkCore.SqlServer` | Database access. |
| `Microsoft.EntityFrameworkCore.Design`, `dotnet-ef` (local tool) | Migrations. |
| `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` | Database health check. |
| `Microsoft.AspNetCore.Mvc.Testing`, xUnit (template) | Backend tests. |
| React, Vite, TypeScript, Oxlint (template) | Frontend application. |
| `vitest`, `jsdom`, `@testing-library/react`, `@testing-library/dom` | Frontend tests. `jsdom` is held at 29 because 30 and later need a newer Node.js than the installed 24.12.0. |

**Files created or modified**

- Root: `.gitignore`, `README.md` (new); `CLAUDE.md`.
- `.claude/rules/`: `testing.md`, `README.md`.
- `context/`: `PLAN.md` (INC-01 status only), `PROGRESS.md`.
- `backend/`: `VeterinaryClinic.slnx`, `dotnet-tools.json`; in `src/VeterinaryClinic.Api/`: `VeterinaryClinic.Api.csproj`, `Program.cs`, `appsettings.json`, `appsettings.Development.json`, `Properties/launchSettings.json`, `Infrastructure/Persistence/` (context and migrations); in `tests/VeterinaryClinic.Api.Tests/`: project file and `HealthEndpointTests.cs`.
- `frontend/`: `package.json`, `package-lock.json`, `vite.config.ts`, TypeScript and Oxlint configuration, `.env.development`, `.gitignore`, `index.html`, `public/favicon.svg`, `src/` (`main.tsx`, `App.tsx`, `health.ts`, `index.css`, `App.test.tsx`).

**Tests and checks**

Run on a copy containing only the 46 files Git would include, against a new empty database (`VeterinaryClinic_CleanCheck`, selected by environment variable and dropped afterwards). Package caches on the machine were not cleared.

| Check | Result |
|---|---|
| `dotnet tool restore`, `restore`, `build` | Passed, 0 warnings, 0 errors. |
| `dotnet ef database update` | Database created and `InitialCreate` applied. |
| `dotnet test` | 2 passed, 0 failed (reachable and unreachable database, real SQL Server). |
| `npm ci`, `npm run build`, `npm run lint` | Passed; 0 vulnerabilities reported. |
| `npm test` | 3 passed, 0 failed. |
| `dotnet format --verify-no-changes` (run in the project folder) | Passed. |
| Start outside Development without a connection string | Fails with the expected configuration error. |

**Completion criteria**

| Criterion | Evidence |
|---|---|
| Git root is the project folder; nothing outside it staged or tracked | `git rev-parse --show-toplevel` returns the project folder; 0 staged files, 0 commits. |
| .NET only in `backend/`, React only in `frontend/`, shared files in root | Listing of includable files shows no misplaced project or source file. |
| Backend targets .NET 10 | `net10.0` in both project files; build output under `net10.0`. |
| Clean copy restores, builds, migrates, starts and tests | Table above; both applications started from the copy. |
| UI shows health result; failure reported when database unreachable | Headless Edge showed "Backend and database are healthy.", then "Backend is running, but the database is unreachable." (endpoint returned 503 `Unhealthy`), then "Backend is unreachable." with the backend stopped. |
| Build output, dependencies and secret files ignored; no credential in tracked files | `git status --ignored` and `git check-ignore`; search of source and configuration found no credential. |

**Remaining work and notes**

- None for INC-01.
- `appsettings.Development.json` sets `TrustServerCertificate=True` for the local server only.
- The `/api` forwarding exists only in the Vite dev server; revisit with OQ-13.

### Connection string change (2026-12-28, user request, after INC-01)

- The key is now `ConnectionStrings:DefaultConnection` (was `ClinicDatabase`), with `Trusted_Connection=True`. Server, database and `DbContext` are unchanged; no new migration.
- The unreachable-database test now derives its connection string from configuration instead of holding a literal.
- Modified: `appsettings.Development.json`, `Program.cs`, `HealthEndpointTests.cs`, `README.md`.
- Verified: build (0 warnings, 0 errors), 2 of 2 backend tests, `dotnet format --verify-no-changes`, `dotnet ef dbcontext info` (`VeterinaryClinic` on `.\SQLEXPRESS`), `dotnet ef database update` and a live `GET /api/health` returning `200 Healthy`. Frontend unchanged and not re-run.

### INC-02 — Authentication and role-based access (completed 2026-12-28)

**Work performed**

- `Employee` (name, role), `UserAccount` (one per employee) and `UserSession` entities added to the existing `ClinicDbContext`, with one migration, `AddAuthentication`.
- Cookie sessions backed by a `UserSessions` row, checked on every request; sign-out deletes the row. The role is read from the database on each request.
- CSRF token required on every request other than GET, HEAD, OPTIONS and TRACE. Endpoints require a signed-in user unless declared otherwise.
- `/api/auth/csrf-token`, `sign-in`, `sign-out` and `me`. `/api/health` now short-circuits before authentication so a session cookie cannot break it when the database is down.
- First administrator created at startup from `FirstAdministrator:*` settings when none exists.
- Sign-in form, signed-in view with sign-out, and navigation filtered by role. The only navigation item so far is Home, as no role-specific screen exists.
- The Vite forwarding works with cookie sessions (same origin in the browser); no change to it.
- Dependencies added: none. Password hashing, cookie authentication and antiforgery are part of ASP.NET Core.

**Defaults chosen where `TASK.md` and the plan are silent** (change on request)

- Session lifetime 8 hours from sign-in, not extended by activity (`Authentication:SessionLifetime`); no "remember me".
- Password length 12 to 128; the minimum is configurable and cannot go below 8. No composition rules.
- Hashing: ASP.NET Core Identity `PasswordHasher` with its default settings.
- Sign-in by user name (up to 64 characters, not case-sensitive); full name required (up to 200).
- An account may have several sessions at once; sign-out ends the current one only.
- Cookies are SameSite=Strict, and `Secure` outside Development.
- No sign-in attempt limiting or account lockout: not in `TASK.md`. Proposed for a user decision before any deployment.

**Files created or modified**

- Root: `README.md`.
- `context/`: `PLAN.md` (INC-02 status only), `PROGRESS.md`.
- `backend/src/VeterinaryClinic.Api/`: `Program.cs`, `Infrastructure/Persistence/ClinicDbContext.cs`, the `AddAuthentication` migration and model snapshot; new `Domain/`, `Application/Authentication/`, `Presentation/` (including `Presentation/Security/`).
- `backend/tests/VeterinaryClinic.Api.Tests/`: `HealthEndpointTests.cs`; new `AuthenticationTests.cs`, `AuthorizationTests.cs`, `FirstAdministratorTests.cs`, `SecretLoggingTests.cs`, `Infrastructure/`.
- `frontend/src/`: `App.tsx`, `App.test.tsx`, `index.css`; new `auth.ts`, `SignInForm.tsx`, `SignedIn.tsx`, `Navigation.tsx`, `navigationItems.ts`, `Navigation.test.tsx`.

**Tests and checks**

| Check | Result |
|---|---|
| `dotnet build` | Passed, 0 warnings, 0 errors. |
| `dotnet test` (real SQL Server, throwaway databases) | 60 passed, 0 failed. |
| `dotnet format --verify-no-changes` | Passed. |
| `npm test` | 17 passed, 0 failed. |
| `npm run build`, `npm run lint` | Passed. |
| `dotnet ef migrations has-pending-model-changes` | No changes. |
| Migration applied to the development database | Applied; 0 employees, accounts and sessions afterwards. |
| Tests can fail | With server-side sign-out, the CSRF middleware and the health short-circuit temporarily disabled, 12 tests failed; with EF sensitive-data logging enabled, the log test reported the session id. Originals restored. |
| End to end: headless Edge, Vite dev server, API, throwaway database | 28 of 28 checks passed: sign-in (both roles), wrong password, cookie flags, reload, restart without a second administrator, CSRF rejection, sign-out, copied cookie rejected, expiry, no password or cookie value in server output. Processes stopped and database dropped. |

The user-secrets route in `README.md` was not exercised, to leave the user's secret store untouched; environment variables were used.

**Completion criteria**

| Criterion | Evidence |
|---|---|
| Unauthenticated calls to protected endpoints return 401 | `AuthorizationTests.ProtectedEndpoint_Returns401_WhenNotSignedIn`; end to end. |
| Wrong role returns 403 | `AuthorizationTests.Role_DecidesAccess`, `WrongRole_Returns403_OnStateChangingRequest`. The application has no single-role endpoint yet, so these use endpoints defined only in the test project. |
| Session cookie rejected after sign-out or expiry | `SignOut_RejectsCopiedCookie`, `Session_IsRejectedAfterItsLifetime_EvenIfUsedMeanwhile`, the two one-sided expiry tests; end to end. |
| State-changing request without a valid CSRF token rejected | CSRF tests in `AuthenticationTests` (missing, invalid, another browser's, pre-sign-in token; POST, PUT, PATCH, DELETE); end to end. |
| Passwords stored only as hashes | `Password_IsStoredOnlyAsSaltedHash`. |
| No password or session value in logs | `SecretLoggingTests` captures all categories at Trace; end-to-end server output. |

The testing requirement for first-administrator creation (created once, not duplicated) is covered by `FirstAdministratorTests`.

**Remaining work and notes**

- None for INC-02. See "Waiting on the user" for the account-management gap.
- Before deployment: serve over HTTPS and keep ASP.NET Core Data Protection keys persistent, or restarts may sign everyone out.

### INC-03 — Employee management (completed 2026-12-28)

**Work performed**

- `Employee` gained `Specialization`, `Rate` (`decimal(12,2)`, optional, not negative) and `IsActive`, in the migration `AddEmployeeManagement`. The generated default for `IsActive` was changed to true so that existing employees stay active.
- Administrator-only `/api/employees` endpoints: list, view, create (with or without an account), update, activate, deactivate, add account, reset password, and a doctor lookup. No delete.
- Deactivated employees cannot sign in and their sessions end. A password reset ends the account's other sessions.
- Sign-in re-checks the account after storing the session, so a concurrent reset or deactivation cannot leave a session behind.
- Employee list, new-employee form and employee page, shown to administrators; screens are selected by the address after `#`. No dependency added.
- Before implementation: `TASK.md`, `CLAUDE.md` and `context/PLAN.md` updated with the user's decisions.

**Defaults chosen where the requirements are silent** (change on request)

- An administrator cannot deactivate themself or change their own role, and one active administrator with an account must remain, also under concurrent requests (database application lock).
- One active state for employee and account (A-12). A doctor is an active veterinarian (A-10). A reset is an administrator setting a new password (A-11).
- Rate and specialization are optional; a rate with more than two decimals is refused, not rounded.
- User names cannot be changed and accounts cannot be removed; deactivate instead.
- Two administrators editing one employee at once: the later save wins.

**Tests and checks**

| Check | Result |
|---|---|
| `dotnet build` | Passed, 0 warnings, 0 errors. |
| `dotnet test` (real SQL Server, throwaway databases) | 124 passed, 0 failed. |
| `dotnet format --verify-no-changes` | Passed. |
| `dotnet ef migrations has-pending-model-changes` | No changes. |
| `npm test` | 29 passed, 0 failed. |
| `npm run build`, `npm run lint` | Passed. |
| Migration applied to the development database | Applied; it holds no employees or accounts. |
| Tests can fail | With the active-state checks, the sign-in re-check, the administrator lock and invariant, and the migration default temporarily broken, 8 tests failed. Sources restored. |
| End to end: headless Edge, Vite dev server, API, throwaway database | 21 of 21 checks passed in the last four runs; 30 extra reset, reload and sign-in cycles passed. Databases dropped. |

**Completion criteria**

| Criterion | Evidence (`EmployeeTests` unless stated) |
|---|---|
| Create, view, edit, deactivate, reactivate; account with either role; password reset | `EmployeeWithoutAccount_IsCreatedViewedAndListed`, `EmployeeWithAccount_CanSignInWithTheAssignedRole`, `Update_ChangesTheAttributes...`, `PasswordReset_...`; end to end. |
| Deactivated: no sign-in, sessions end, not offered as doctor | `DeactivatedEmployee_CannotSignIn...`, `DoctorLookup_OffersActiveVeterinariansOnly`; end to end. |
| After reset, old password and sessions fail | `PasswordReset_ReplacesThePasswordAndEndsTheSessions`; end to end. |
| No password or hash in responses or logs | `NoResponse_ContainsAPasswordOrHash`, `SecretLoggingTests`. |
| Other roles denied every employee endpoint | `Endpoint_Returns403_ForAVeterinarian_AndChangesNothing`, `Endpoint_Returns401_WhenNotSignedIn`. |
| Last active administrator cannot be removed | `LastAdministrator_CannotBeRemoved...`, `AdministratorChanges_WaitForEachOther`, `AdministratorsDeactivatingEachOtherAtOnce_LeaveOneActive`. |
| Existing rows survive the migration | `EmployeeMigrationTests`. |

**Unresolved**

- One early end-to-end run timed out signing in with a new password right after a rejected attempt with the old one. It did not recur in later runs or in the 30 cycles; the cause is unknown.
- A request the browser abandons (for example on reload) is logged as an error with "Operation cancelled by user", from the session check (INC-02) or the health check (INC-01). Harmless, but noisy.

### INC-03A — Backend architecture refactoring (completed 2026-12-28)

**Work performed**

- Added repository interfaces (employees, accounts, sessions, database readiness) and `IUnitOfWork`, with implementations in `Infrastructure/Repositories/`.
- Added `IEmployeeService`, `ISessionService` and `IFirstAdministratorSeeder`; the services are in `Application/Services/` and use only those repository interfaces.
- The administrator lock is in `EmployeeRepository`; unique-violation detection and transactions are in `UnitOfWork`.
- Ending the replaced session at sign-in moved from `AuthController` into `SessionService`.
- The seeder is now a scoped service, started by `FirstAdministratorHostedService`. Cookie handling is in `SessionCookieEvents`, which receives the session service through its constructor.
- Entity mappings moved into `Infrastructure/Persistence/Configurations/`. No migration.
- The HTTP API, database schema and frontend are unchanged.

**Observable differences**

- The log category of the first-administrator messages now names the `Application.Services` namespace. The messages are the same.
- The administrator lock now refuses to run without a transaction. No existing path calls it that way.

**Tests and checks**

| Check | Result |
|---|---|
| Behaviour tests added before the move, run on the old code | 130 passed: 124 existing and 6 new (hash upgrade, failed sign-in keeping the session, expired-session cleanup, rollback of reset and deactivation). |
| `dotnet build` | Passed, 0 warnings, 0 errors. |
| `dotnet test` | 139 passed, 0 failed. Existing tests changed only where they name moved types. |
| `dotnet format --verify-no-changes` | Passed. |
| Database model | No pending changes; the generated SQL schema script is identical to the one from before. |
| `npm test`, `npm run build`, `npm run lint` | 29 tests passed; build and lint passed. |
| Tests can fail | With the lock, last-administrator check, sign-in re-check, active-state checks, conditional hash upgrade, ending of the replaced session, reset transaction and a Scoped registration broken, 11 tests failed. Sources restored. |
| Real server against a throwaway database, HTTP client | 19 of 19 checks passed; database dropped. The browser run was not repeated, as the frontend did not change. |

**Completion criteria**

| Criterion | Evidence |
|---|---|
| Nothing outside Infrastructure uses `ClinicDbContext`, EF Core or SQL Server types | `ArchitectureTests.OnlyInfrastructureSeesTheDatabaseTechnology` (signatures) and a source search of `Application/` and `Presentation/`. |
| Controllers and services receive interfaces; Scoped registrations | `ArchitectureTests`. |
| No repository saves changes or returns `IQueryable` | Source search; `RepositoryInterfaces_DoNotExposeQueryables`. |
| Behaviour preserved; no pending model changes | Table above. |

**Unresolved**

- The unchecked `sp_getapplock` result, carried over from INC-03, was fixed afterwards (below).

### Administrator lock fix (INC-03 defect, completed 2026-12-28)

**Defect:** `LockAdministratorChangesAsync` ignored the result of `sp_getapplock`, which reports a refusal only by returning a negative value. A refused deactivation or demotion went ahead without protection. With the default settings a long wait already failed through the client's command timeout; the gap applied when SQL Server returned a refusal instead, for example with a lock timeout on the session.

**Changes**

- `EmployeeRepository` reads the return value and throws unless the lock was granted (0 or 1).
- `EmployeeService` ends the transaction when the lock is not obtained.
- No change to the API, schema, lock name, lock mode or wait time. A refused request answers 500 and changes nothing.

**Tests and checks**

| Check | Result |
|---|---|
| New `AdministratorLockTests` on the unfixed code | 6 of 7 failed: deactivation and demotion returned 200 while another connection held the lock. The command-timeout test passed. |
| `dotnet build` | Passed, 0 warnings, 0 errors. |
| `dotnet test` | 146 passed, 0 failed, three runs in a row. |
| `dotnet format --verify-no-changes`, pending model changes | Passed; none. |
| Tests can fail | Without the transaction disposal, `RefusedLock_LeavesNoTransactionOpen` failed. |

The frontend did not change and its tests were not re-run.

### Lock conflict answers 409 (2026-12-28, user suggestion)

- A change that cannot get the administrator lock, because SQL Server refuses it or the command times out, now answers 409 "Another administrator change is in progress. Try again." instead of 500. A failed lock request for another reason stays 500.
- `TryLockAdministratorChangesAsync` returns false for those cases; the check on the result and its tests are kept and updated.
- Verified: 146 backend tests passed after the change, before INC-04 was started; included in the runs below.

### INC-04 — Owner management (completed 2026-12-28)

**Work performed**

- `Owner` (full name, phone, optional email, archive time) with the migration `AddOwners`, which adds the table and the phone index only.
- Administrator-only `/api/owners`: list active or archived, view, create, update, archive (`DELETE`) and restore. There is no way to remove an owner.
- Owner list, new-owner form and owner card with archive and restore.
- `Failure` moved to `Application/Common/`, its HTTP mapping to `Presentation/FailureResponses.cs`, and the frontend's request-result handling to `api.ts`, so employees and owners share them.
- Before implementation: `TASK.md` and `context/PLAN.md` updated with the owner archival decisions.

**Defaults chosen where the requirements are silent** (change on request)

- An archived owner is read-only until restored (A-13). Phone and email formats and no uniqueness (A-14).
- Archiving or restoring twice changes nothing; the first archive time is kept.
- Two administrators editing one owner at once: the later save wins.

**Tests and checks**

| Check | Result |
|---|---|
| `dotnet build` | Passed, 0 warnings, 0 errors. |
| `dotnet test` | 184 passed, 0 failed (38 new in `OwnerTests`). |
| `dotnet format --verify-no-changes`, pending model changes | Passed; none. |
| `npm test` | 37 passed (8 new in `Owners.test.tsx`). |
| `npm run build`, `npm run lint` | Passed. |
| Migration applied to the development database | Applied. |
| Tests can fail | With the archived-owner guard and the list filter removed, 3 owner tests failed. Sources restored. |
| End to end: headless Edge, Vite dev server, API, throwaway database | 16 of 16 checks passed; database dropped. |

**Completion criteria**

| Criterion | Evidence (`OwnerTests` unless stated) |
|---|---|
| Create, view, edit, archive, restore from the UI | `Owners.test.tsx`; end to end. |
| Archived owner leaves the list, is listed as archived, is read-only, keeps its data | `Delete_ArchivesTheOwner_AndKeepsTheRecord`, `ArchivedOwner_CannotBeChanged_UntilRestored`; end to end. |
| Restoring returns it unchanged; nothing is physically deleted | Same tests; `IOwnerRepository` has no delete method. |
| Field-level validation errors | `InvalidOwner_IsRejectedWithTheField_AndNothingIsStored`. |
| Other roles denied | `Endpoint_Returns403_ForAVeterinarian_AndChangesNothing`, `Endpoint_Returns401_WhenNotSignedIn`. |
| Phone index in a migration | `PhoneIndex_IsCreatedByTheMigrations`. |

**Not enforced yet, because the records do not exist**

| Decision (`TASK.md` §5.1) | Due in |
|---|---|
| An owner with open appointments cannot be archived. | INC-08. **Until then any owner can be archived.** |
| No new appointments for an archived owner or their pets. | INC-08 |
| Archiving leaves pets untouched; transfer is explicit. | INC-05 |
| History stays accessible to authorized staff. | INC-11, INC-13 |

### INC-05 — Pet management (completed 2026-12-28)

**Work performed**

- `Pet` and `PetWeight` with the migration `AddPets`: two new tables, indexes on pet name and chip number, and no cascading deletes.
- Administrator-only endpoints: an owner's active or archived pets, view, register, update, transfer, archive (`DELETE`), restore, and add and list weights.
- Pets on the owner card, a registration form, and a pet card with the weight history and a separate transfer action.
- Before implementation: `TASK.md` and `context/PLAN.md` updated with the weight, archiving and transfer decisions.

**Defaults chosen where the requirements are silent** (`context/PLAN.md` A-15 to A-20, change on request)

- No new pet for, or transfer to, an archived owner. A pet of an archived owner can still be edited and weighed.
- Weight in kilograms, up to three decimals, dated between birth and today; the history is add-only.
- An archived pet is read-only and listed separately on the owner card.
- Administrators only, until veterinarians have assigned appointments.
- Transferring to the current owner changes nothing. No record of past transfers is kept: none is required.
- The same chip number can be entered for two pets (OQ-20).

**Tests and checks**

| Check | Result |
|---|---|
| `dotnet build` | Passed, 0 warnings, 0 errors. |
| `dotnet test` | 238 passed, 0 failed (54 new in `PetTests`). |
| `dotnet format --verify-no-changes`, pending model changes | Passed; none. |
| `npm test` | 46 passed (9 new in `Pets.test.tsx`). |
| `npm run build`, `npm run lint` | Passed. |
| Migration applied to the development database | Applied. |
| Tests can fail | With the archived-owner, archived-pet and birth-date guards removed and the current weight reversed, 5 pet tests failed. Sources restored. |
| End to end: headless Edge, Vite dev server, API, throwaway database | 14 of 14 checks passed; database dropped. |

**Completion criteria**

| Criterion | Evidence (`PetTests` unless stated) |
|---|---|
| Every pet has one existing owner | Required foreign key; `Registration_NeedsAnExistingActiveOwner`. |
| Archiving keeps the pet and weights; restoring returns it | `ArchivedPet_IsKeptAndReadOnly_UntilRestored`; end to end. |
| Owner archiving changes no pet | `ArchivingAndRestoringAnOwner_LeavesTheirPetsUntouched`; end to end. |
| Owner changes only by transfer, to an active owner; history stays | `Update_ChangesTheAttributes_ButNeverTheOwnerOrArchiveState`, `Transfer_...`; end to end. |
| Current weight and dated history | `WeightHistory_KeepsEveryEntry_AndShowsTheLatestAsCurrent`, `Pets.test.tsx`; end to end. |
| Active and archived pets on the owner card | `Pets.test.tsx`; end to end. |
| Indexes in migrations; no cascading delete | `ChipNumberAndNameIndexes_AreCreatedByTheMigrations`, `Database_RefusesToRemoveARecordThatHistoryDependsOn`. |
| Authorization | `Endpoint_Returns401_...`, `Endpoint_Returns403_...`. |

**Not enforced yet, because appointments do not exist**

| Decision (`TASK.md` §5.1) | Due in |
|---|---|
| A pet or owner with open appointments cannot be archived. | INC-08. **Until then any pet or owner can be archived.** |
| Weight entries belong to a visit where there is one. | INC-10 |
| Veterinarians follow weight changes. | INC-08 (view), INC-10 (record) |
| An owner's timeline shows only appointments booked under that owner. | INC-08 (stored), INC-11 (shown) |

### INC-06 to INC-20 (completed 2026-12-28)

| ID | Delivered |
|---|---|
| INC-06 | Search by owner name, phone, pet name, chip number. |
| INC-07 | Service and medication catalogs with activate and deactivate. |
| INC-08 | Booking, appointment table with filters, veterinarian access; open appointments block archiving and transfer. |
| INC-09 | State service with status audit; per-appointment lock. |
| INC-10 | Clinical record and weight at a visit. |
| INC-11 | Pet history and owner timeline. |
| INC-12, 13 | Line items (name and price copied when added), server totals, amount audit, prescriptions. |
| INC-14, 15 | Payments, balance, Paid and Closed. |
| INC-16 | Invoice view with printing. |
| INC-17 | One-step rollback. |
| INC-18, 19 | Attachments and pet photos, type checked by content. |
| INC-20 | Vaccinations on the pet card. |

**Checks (final)**: `dotnet build` 0 warnings; `dotnet test` 328 passed; format and pending-model checks passed; `npm test` 49 passed; frontend build and lint passed; migrations applied to the development database; headless Edge run of the whole visit lifecycle 11 of 11 (before the last performer and history-link changes, which the test suites cover).

**Limitations**

- The screens cannot change a line item's quantity or a prescription (remove and add again; the API can change them) or choose a performer.
- A wrong payment cannot be corrected, and nothing can be refunded.
- Uploaded files and photos cannot be removed. They live in `App_Data/files`, which must be backed up with the database.
- Lists are not paginated; search returns at most 50 owners and 50 pets.
- Catalog, search, invoice, attachment and photo screens have no component tests; the browser run covers them.

### Completion evidence, INC-06 to INC-20

| INC | Criteria | Backend evidence |
|---|---|---|
| 06 | Each field finds its record; archived hidden; veterinarian denied | `SearchTests` |
| 07 | Administrators manage catalogs; duplicates and bad prices refused; deactivation | `CatalogTests`, `ReviewFixTests.Medication_...` |
| 08 | Booking, filters, veterinarian scope; open visits block archiving and transfer; no race with archiving | `AppointmentTests`, `ConcurrencyTests`, `ReviewFixTests.Doctor_...` |
| 09 | Every state pair; roles, reason, audit; concurrent attempts | `AppointmentTests`, `ConcurrencyTests` |
| 10 | Record and visit weight by the assigned veterinarian; editable statuses | `VisitRecordTests`, `ReviewFixTests.ClinicalRecordAndPrescriptions_ByStatus` |
| 11 | History follows the pet; owner timeline keeps its visits | `VisitRecordTests` |
| 12 | Totals, rounding, price copy, audit, editing by status | `BillingTests`, `ReviewFixTests` |
| 13 | Prescriptions added, edited, validated; no charge | `BillingTests`, `ReviewFixTests.ItemsAndPrescriptions_...` |
| 14 | Balance, partial payments, overpayment refused, concurrency | `BillingTests`, `ConcurrencyTests` |
| 15 | Paid only at zero balance; Closed terminal | `BillingTests`, `AppointmentTests` |
| 16 | Invoice matches the visit; administrators only | `FileRollbackTests.InvoiceAndVaccinations_...`, `EndpointAccessTests` |
| 17 | One step, administrator only, audited | `FileRollbackTests.Rollback_...` |
| 18 | Type and size by content, safe names, authorised download | `FileRollbackTests.Files_...` |
| 19 | Images only; archived pet refused | `FileRollbackTests`, `ReviewFixTests.ArchivedPet_TakesNoPhoto` |
| 20 | Vaccinations from the items of the visit | `FileRollbackTests.InvoiceAndVaccinations_...` |

Screens: `Appointments.test.tsx`, `Screens.test.tsx` and `frontend/e2e/lifecycle.mjs`.

### Final-review fixes (completed 2026-12-28)

- **Access:** veterinarians receive no money anywhere; cancelled assignments give no pet access; edit controls only on their own visits; 5 failed sign-ins lock an account for 15 minutes.
- **Rules:** payment reversal entries; correction notes after Closed; cancelling a mistaken start; no records before check-in; no overlapping appointments per veterinarian.
- **Bugs:** replacing a doctor who can no longer treat; pet registration racing owner archiving; the `9999-12-31` date filter.
- **Screens:** duration, quantity and prescription editing, performer choice, reversal, correction notes.
- **Tests:** `ReviewFixTests`, `Screens.test.tsx` and a repository end-to-end run (`npm run e2e`).
- **Migration:** `AddReviewFixes`; existing appointments get 30 minutes.

| Check | Result |
|---|---|
| `dotnet build`, format, pending model changes | Passed, 0 warnings. |
| `dotnet test` | 349 passed. |
| `npm test`, build, lint | 61 passed; passed. |
| `npm run e2e` | 13 of 13; its database dropped. |

**Remaining limitations**

- Lists are not paginated; search returns at most 50 of each.
- Simultaneous edits of an owner, pet or employee: the later save wins.
- A failed save after an upload can leave an unused file in `App_Data/files`.
- The invoice has no clinic details or invoice number.
- Uploaded files cannot be removed (by decision).
- A burst of simultaneous guesses can get a few more than 5 attempts before the lock applies.
- Lockout can be used to keep a known user name locked for 15 minutes at a time.
- The audit log has no screen.

### Employee rating (completed 2026-12-28)

- `Rate` is now `Rating`: optional, 1 to 5, one decimal place, in the API (`rating`), screens and database (`RenameRateToRating`, which clears old values outside 1 to 5). Earlier entries above keep the old name.

### UI redesign (completed 2026-12-28)

- Frontend only: shared styles, sidebar navigation, cards, status badges, inline SVG icons, light and dark themes, phone layout. No new dependencies.
- The home route, previously blank, now shows shortcuts to the sections the role may open. There are still no dashboard statistics; `TASK.md` does not ask for any.
- Verified: `npm test` (61 passed), `npm run lint`, `npm run build`, `npm run e2e` (13 of 13) and screenshots of the main screens. Invoice print output was not checked.
- Follow-up: the Appointments screen now has a "Book appointment" button for administrators, which finds the pet (`#/appointments/new`) and then opens the booking form. Verified: `npm test` (63 passed), `npm run lint`, `npm run build`; not checked in a browser.

### Screen guidance and confirmations (completed 2026-12-28)

- Frontend only: confirmation dialogs for important changes; notes saying who takes the next step and why a form is unavailable; total and amount paid in Payments; dosage, frequency and course of prescriptions in the history.
- Verified: `npm test` (67 passed), `npm run build`, `npm run lint`, `npm run e2e` (13 of 13), `dotnet build` (0 warnings), `dotnet test` (350 passed), format check.

### Task 3 — agents, QA and bug fixes (in progress, 2026-12-29)

No increment status changed. Details: `context/TASK3.md`, `context/qa/BUGS.md`, `context/qa/QA_REPORT.md`.

**Work performed**

- Specialized agents, Playwright MCP and an isolated QA environment set up.
- Read-only and write-mode browser QA; eight bugs documented.
- 56 requirement regression test cases added (backend).
- BUG-002 to BUG-006 fixed in the frontend and BUG-007 in `PetService`, each with regression tests. No migration or dependency.

**Tests and checks**

| Check | Result | Source |
|---|---|---|
| `dotnet build` | 0 warnings, 0 errors | Main session, Stage 2 |
| `dotnet test` | 408 passed | Main session, Stage 2 |
| `dotnet format --verify-no-changes` | Passed | Main session, Stage 2 |
| `npm test` | 88 passed | Main session, Stage 2 |
| `npm run lint`, `npm run build` | Passed | Main session, Stage 2 |
| `npm run e2e` | 13 of 13; its database dropped | Main session, Stage 2 |
| Browser re-checks | BUG-002 to BUG-007 passed | `qa` agent and main session |
| Development database | Same checksums as before the fixes | Main session, Stage 2 |

**Remaining work**

- Decide and handle BUG-001 (BUG-008 was fixed later in INC-21, below).
- One behaviour-preserving refactoring.
- Final backend, frontend, end-to-end and browser verification, then final documentation and user review.

### INC-21 — Appointment list shows only results for the selected filters (BUG-008)

Status: completed (all gates passed). Attempt 1, 2026-12-30. BUG-008 was verified in the browser afterwards.

**Work performed**

- The list's results are a component keyed by the request for the selected filters, with a "Loading..." indication. `useLoaded`, the backend and the API are unchanged; no dependency added.

**Files**

- `frontend/src/AppointmentList.tsx`, `frontend/src/Appointments.test.tsx`, `context/qa/BUGS.md`, `context/PLAN.md` (status), `context/PROGRESS.md`

**Tests and checks**

- Before the fix: 4 of the 6 new tests failed (loading and failure cases); the late-response and session-ended tests passed.
- After it: `npm test` 94 passed; `npm run lint` and `npm run build` passed. Backend tests and `npm run e2e` not run.

**Completion criteria**

| Criterion | Evidence (`Appointments.test.tsx`) |
|---|---|
| Loading, including first load: indication, no rows or empty message | First-load and filter-loading tests |
| Refused or failed: error only | Refused and broken-off tests |
| Success: only its rows or "No appointments.", no earlier error or loading | Filter-loading, refused, broken-off and late-response tests |
| Late earlier answer does not replace a later one | Late-response test |
| Ended session returns to sign-in | Session-ended test |
| Other screens using `useLoaded` unchanged | `useLoaded.ts` not changed; full frontend suite passed |

Deviations: none

**Gate results (orchestrator, 2026-12-30)**

| Gate | Result |
|---|---|
| G1 Implementation | PASS (DONE) |
| G2 Review | PASS |
| G3 Tests | PASS: `dotnet build`; `dotnet test` 408 passed; `dotnet format`; `npm run build`; `npm test` 94 passed; `npm run lint`; `npm run e2e` 13 of 13 |
| G4 Untouched | PASS |

Forward validation was not due.

**Browser verification (2026-12-30, after the run)**

- Passed: delayed, aborted, late-response and successful filtering. Details and screenshots are in `context/qa/BUGS.md`, BUG-008.

## History

| Date | Mode | Summary |
|---|---|---|
| 2026-12-28 | Mode 1 — Initial Planning | Inspected project documents and repository layout; created `context/PLAN.md` and `context/PROGRESS.md`. No application files changed. |
| 2026-12-28 | Mode 3 — Escalation / Re-scoping | INC-01 had been stopped before implementation on OQ-13 and OQ-30. Recorded the user's decisions and the `TASK.md` §6 technology, resolved OQ-30, narrowed OQ-13 to authentication and updated INC-01. All increments remain `pending`. No application files changed. |
| 2026-12-28 | Implementation — INC-01 | Built and verified the project foundation. INC-01 `completed`; INC-02 to INC-20 remain `pending`. |
| 2026-12-28 | Implementation — INC-02 | Built and verified cookie-session sign-in and role-based access. INC-02 `completed`; INC-03 to INC-20 remain `pending`. |
| 2026-12-28 | Implementation — INC-03 | Recorded the user's decisions on rate and accounts, then built and verified employee management. INC-03 `completed`; INC-04 to INC-20 remain `pending`. |
| 2026-12-28 | Architecture convention | Recorded the mandatory Repository Pattern and dependency injection, reviewed INC-01 to INC-03 against it and added INC-03A (`pending`). Documentation only; no code changed and no tests run. |
| 2026-12-28 | Implementation — INC-03A | Moved the backend to repository and service interfaces and verified unchanged behaviour. INC-03A `completed`; INC-04 to INC-20 remain `pending`. |
| 2026-12-28 | Defect fix — administrator lock | A refused administrator lock now fails the operation. Verified; no increment status changed. |
| 2026-12-28 | Implementation — INC-04 | Recorded the owner archival decisions, made lock conflicts answer 409, then built and verified owner management. INC-04 `completed`; INC-05 to INC-20 remain `pending`. |
| 2026-12-28 | Implementation — INC-05 | Recorded the weight, pet archiving and transfer decisions, then built and verified pet management. INC-05 `completed`; INC-06 to INC-20 remain `pending`. |
| 2026-12-28 | Implementation — INC-06 to INC-20 | All remaining increments implemented and verified. |
| 2026-12-28 | Final review and fixes | Review approved; findings fixed and verified. |
| 2026-12-29 | Task 3 — setup and QA | Agents, Playwright MCP and QA environment set up; read-only and write-mode QA run; eight bugs documented. |
| 2026-12-29 | Task 3 — fixes (incomplete) | BUG-002 to BUG-007 fixed and tests added; BUG-007 browser verification interrupted at the user's request. |
| 2026-12-29 | Task 3 — documentation audit | Documentation only; no code or tests changed and nothing run. |
| 2026-12-29 | Task 3 — verification checkpoint | All checks and end to end passed; BUG-007 verified. No code or tests changed. |
