# Veterinary Clinic

A web application for running a veterinary clinic. See `TASK.md` for what it must do and `context/PLAN.md` for how it is being built. It covers staff sign-in, employees, owners, pets, service and medication catalogs, search, appointments with their lifecycle, clinical records, prescriptions, billing, invoices, files and vaccinations.

## Layout

| Path | Content |
|---|---|
| `backend/` | ASP.NET Core Web API (C#, .NET 10), solution file and tests. |
| `frontend/` | React + TypeScript + Vite application, tested with Vitest. |

## Backend architecture

A request passes from a controller to a service interface, from the service to repository interfaces, and from their implementations to the database through Entity Framework Core. ASP.NET Core dependency injection connects them.

| Layer, in `backend/src/VeterinaryClinic.Api/` | Responsibility |
|---|---|
| `Presentation/` | HTTP: controllers, request and response types, security middleware. |
| `Application/` | Business logic in services, and the service and repository interfaces. |
| `Domain/` | Entities and enums. |
| `Infrastructure/` | Database access: repositories, `ClinicDbContext`, mappings and migrations. |

The exact folders and rules are in `.claude/rules/backend.md`.

## Prerequisites

- .NET 10 SDK
- Node.js 22.13 or later, with npm
- Microsoft SQL Server. The development default is the local `SQLEXPRESS` instance with Windows authentication; your account needs the right to create databases.
- SQL Server Management Studio (SSMS), to inspect and administer the database. Not needed to build, run or test.

## Backend

Run these from `backend/`.

```sh
dotnet tool restore                                       # installs dotnet-ef locally, version pinned in dotnet-tools.json
dotnet restore VeterinaryClinic.slnx
dotnet build VeterinaryClinic.slnx
dotnet ef database update --project src/VeterinaryClinic.Api   # creates or upgrades the database
dotnet run --project src/VeterinaryClinic.Api             # http://localhost:5080
dotnet test VeterinaryClinic.slnx
```

`GET http://localhost:5080/api/health` returns `200 Healthy`, or `503 Unhealthy` when the database cannot be reached.

The tests need the SQL Server. They create a temporary `VeterinaryClinic_Tests_<id>` database and drop it afterwards; the development database is not used.

Add a migration after a model change:

```sh
dotnet ef migrations add <Name> --project src/VeterinaryClinic.Api --output-dir Infrastructure/Persistence/Migrations
```

Check formatting with `dotnet format VeterinaryClinic.slnx --verify-no-changes`.

### Database connection

The backend reads `ConnectionStrings:DefaultConnection`. The local development value is in `backend/src/VeterinaryClinic.Api/appsettings.Development.json`:

| Part | Value |
|---|---|
| `Server` | `.\SQLEXPRESS` |
| `Database` | `VeterinaryClinic` |
| `Trusted_Connection` | `True` (Windows authentication, no password) |
| `TrustServerCertificate` | `True` (local development only) |
| `Connect Timeout` | `5` seconds |

To set up a local database:

1. Check that the `SQL Server (SQLEXPRESS)` Windows service is running.
2. From `backend/`, run `dotnet ef database update --project src/VeterinaryClinic.Api`. It creates the database if needed and applies the migrations.
3. Run `dotnet ef dbcontext info --project src/VeterinaryClinic.Api` to see which server and database are in use.

To use another server, override the value with user secrets or the `ConnectionStrings__DefaultConnection` environment variable. Never put a password in a tracked file.

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<connection string>" --project src/VeterinaryClinic.Api
```

`appsettings.json` holds no connection string. Outside the Development environment there is no default, so supply the value through the environment or the host's secret store; the application does not start without it.

## Sign-in

Only employees have accounts; pet owners do not sign in.

### First administrator

When the backend starts and no administrator account exists, it creates one from three settings:

| Setting | Rule |
|---|---|
| `FirstAdministrator:UserName` | Up to 64 characters. Not case-sensitive. |
| `FirstAdministrator:Password` | 12 to 128 characters. |
| `FirstAdministrator:FullName` | Up to 200 characters. |

No account or password is built in, and these values must never be put in a tracked file.

1. Apply the migrations (`dotnet ef database update --project src/VeterinaryClinic.Api`).
2. From `backend/`, store the settings with .NET user secrets, replacing the placeholders. Keep the single quotes.

   ```sh
   dotnet user-secrets set 'FirstAdministrator:UserName' '<user name>' --project src/VeterinaryClinic.Api
   dotnet user-secrets set 'FirstAdministrator:Password' '<password>'  --project src/VeterinaryClinic.Api
   dotnet user-secrets set 'FirstAdministrator:FullName' '<full name>' --project src/VeterinaryClinic.Api
   ```

3. Start the backend. The log says `Created the first administrator account.`
4. Start the frontend and sign in at http://localhost:5173.
5. Remove the password, which is no longer needed:

   ```sh
   dotnet user-secrets remove 'FirstAdministrator:Password' --project src/VeterinaryClinic.Api
   ```

User secrets are kept outside the repository, in plain text in your Windows profile, and are read only in the Development environment. Your shell may also keep the command in its history.

Elsewhere, or instead of user secrets, set the environment variables `FirstAdministrator__UserName`, `FirstAdministrator__Password` and `FirstAdministrator__FullName` (two underscores) for the backend process.

Behaviour to know about:

- Once an administrator exists, the settings are ignored. Changing them does not change the password or add an account; use the Employees screen (below) for that.
- If the settings are incomplete or break the rules above while no administrator exists, the backend does not start and the error names the setting.
- If none are set, the backend starts and logs a warning; nobody can sign in until you set them and restart.
- If the database is unreachable or not migrated at startup, the check is skipped with a warning. Restart after fixing it.

### Sessions

- Sign-in sets an HttpOnly, SameSite=Strict session cookie. Outside the Development environment it is also `Secure`, so the application must be served over HTTPS.
- A session ends after 8 hours, at sign-out, or (in the browser) when the browser is closed. Activity does not extend it. Signing out removes the session on the server, so a copy of the cookie stops working too.
- Every request other than `GET`, `HEAD`, `OPTIONS` and `TRACE` needs an `X-CSRF-TOKEN` header with a token from `GET /api/auth/csrf-token`. Fetch a new token after signing in or out.
- Endpoints require a signed-in user unless they declare otherwise.

| Endpoint | Purpose |
|---|---|
| `GET /api/auth/csrf-token` | Token for the CSRF header. Anonymous. |
| `POST /api/auth/sign-in` | `{ "userName": "...", "password": "..." }`. Anonymous. |
| `POST /api/auth/sign-out` | Ends the current session. |
| `GET /api/auth/me` | The signed-in user's name and role. |

### Settings

Optional; override them like any other ASP.NET Core setting.

| Setting | Default | Meaning |
|---|---|---|
| `Authentication:SessionLifetime` | `08:00:00` | How long a session lasts. |
| `Authentication:MaxFailedSignIns`, `Authentication:LockoutDuration` | `5`, `00:15:00` | Wrong passwords in a row before an account is locked. A password reset unlocks it. |
| `Authentication:MinimumPasswordLength` | `12` | Applies to every new password. At least 8. |

## Employees

Administrators manage employees on the **Employees** screen; other roles have no access.

- An employee has a full name, a role, an optional specialization and an optional rating from 1 to 5 (one decimal place allowed). Nothing is calculated from it.
- A sign-in account can be created with the employee or added later. Each employee has at most one, and user names are not case-sensitive.
- There is no e-mail or self-service reset. An administrator sets a new password on the employee's page and passes it to the employee. This ends the employee's sessions. Existing passwords are stored only as hashes and cannot be shown.
- Deactivating an employee ends their sessions, stops them signing in and removes them from the doctor lookup. Employees are never deleted.
- You cannot deactivate yourself or change your own role, and at least one active administrator with an account always remains.

| Endpoint (Administrator only) | Purpose |
|---|---|
| `GET /api/employees`, `GET /api/employees/{id}` | List and view. |
| `GET /api/employees/doctors` | Active veterinarians, for assigning a doctor. |
| `POST /api/employees` | Create, optionally with `"account": { "userName", "password" }`. |
| `PUT /api/employees/{id}` | Update `fullName`, `role`, `specialization`, `rating`. |
| `POST /api/employees/{id}/activate`, `/deactivate` | Change the active state. |
| `POST /api/employees/{id}/account` | Add an account to an employee without one. |
| `PUT /api/employees/{id}/account/password` | Reset the password. |

Changes to an employee's role or active state run one at a time. A request that cannot get its turn answers `409`; try it again.

## Owners

Administrators manage owners on the **Owners** screen; other roles have no access.

- An owner has a full name, a phone number (5 to 15 digits) and an optional email.
- Deleting an owner archives the record; nothing is removed. Archived owners are listed separately, can be read but not changed, and can be restored.

| Endpoint (Administrator only) | Purpose |
|---|---|
| `GET /api/owners`, `GET /api/owners?archived=true` | List active or archived owners. |
| `GET /api/owners/{id}` | View. |
| `POST /api/owners`, `PUT /api/owners/{id}` | Create or update `fullName`, `phone`, `email`. |
| `DELETE /api/owners/{id}` | Archive. |
| `POST /api/owners/{id}/restore` | Restore. |

## Pets

Administrators manage pets from the owner card; other roles have no access.

- A pet has a name, species (dog, cat or other), sex and one owner. Breed, date of birth, coloring and chip or tattoo number are optional.
- Weight is kept as a dated history in kilograms. Entries are only added; to correct one, add another for the same date. The current weight is the latest.
- Deleting a pet archives it: nothing is removed, it is read-only, and it can be restored.
- Transferring a pet to another active owner is a separate action. The history stays with the pet.
- Archiving an owner does not change their pets. A pet cannot be registered under, or transferred to, an archived owner.

| Endpoint (Administrator only) | Purpose |
|---|---|
| `GET /api/owners/{id}/pets`, `?archived=true` | An owner's active or archived pets. |
| `GET /api/pets/{id}` | View. |
| `POST /api/pets` | Register, with `ownerId`. |
| `PUT /api/pets/{id}` | Update; the owner cannot be changed this way. |
| `POST /api/pets/{id}/transfer` | `{ "ownerId": ... }`. |
| `DELETE /api/pets/{id}`, `POST /api/pets/{id}/restore` | Archive and restore. |
| `GET /api/pets/{id}/weights`, `POST /api/pets/{id}/weights` | Weight history; add `{ "kilograms", "measuredOn" }`. |

## Catalogs, search and appointments

Administrators manage **Services** and **Medications** (deactivated, never deleted) and use **Search**. Veterinarians use **Appointments** and see only their own visits and their patients' pet cards.

Lifecycle: an administrator books (from the pet card) and checks in; the assigned veterinarian starts treatment, records it and marks it ready; the administrator records payments, marks it paid and closes it. An administrator can cancel before treatment (with a reason) and roll back one step. A mistaken start can be cancelled if nothing was recorded. Records are made from check-in. A veterinarian cannot be double-booked (30 minutes unless set otherwise). A wrong payment is reversed, not edited, while Ready; after Closed an administrator adds a correction note. Veterinarians see no prices or payments, and a pet only through a live assignment. See `context/PLAN.md` §3.4 and §3.5.

| Endpoint | Purpose |
|---|---|
| `GET /api/search?q=` | Owners and pets. |
| `/api/services`, `/api/medications` | Catalogs. |
| `/api/appointments` (filters `status`, `date`, `doctorId`, `petId`, `pet`) | List, book, view, update. |
| `/api/appointments/{id}/transitions`, `/rollback` | Status changes. |
| `/api/appointments/{id}/clinical`, `/weight`, `/items`, `/prescriptions` | Visit record. |
| `/api/appointments/{id}/payments`, `/invoice`, `/attachments` | Billing and files. |
| `/api/appointments/{id}/payments/{paymentId}/reversal`, `/correction-notes` | Corrections. |
| `/api/pets/{id}/history`, `/vaccinations`, `/photos`; `/api/owners/{id}/history` | History. |

### Uploaded files

Attachments and photos (JPEG, PNG, PDF) are stored in `Storage:Path`, default `App_Data/files` under the backend project and not tracked by Git. `Storage:MaxFileBytes` defaults to 10 MB. Back the folder up together with the database.

## Frontend

Run these from `frontend/`.

```sh
npm ci
npm run dev      # http://localhost:5173
npm run build
npm test
npm run lint
npm run e2e      # Windows with Edge and SQL Server; ports 5080, 5173 and 9333 free
```

## Orchestrator

`/run-orchestrator` is a Claude Code command that takes pending increments in `context/PLAN.md` through implementation, parallel code review and tests, and one commit each. After a run in which all of them pass, it updates `CHANGELOG.md` in a further commit. It never pushes.

Prerequisites, besides those above:

- Claude Code, started in the repository root, with the workspace trust dialog accepted. Without it the orchestrator's guard hook does not run.
- Git.
- The .NET 10 SDK, and Node.js 22.13 or later with npm. `node` must be on the path for the hooks.
- A running SQL Server.
- Microsoft Edge, and ports 5080, 5173 and 9333 free, for the end-to-end run.

Set up once: `dotnet tool restore` in `backend/`, and `npm ci` in `frontend/`.

Type these in Claude Code; only you can start the command:

| Command | Effect |
|---|---|
| `/run-orchestrator --check` | Checks that every agent answers. Implements and commits nothing. |
| `/run-orchestrator INC-xx` | Runs that increment. Several IDs may be given. |
| `/run-orchestrator` | Runs every pending increment, in dependency order. |

To run an increment it must be `pending` in `context/PLAN.md` with its dependencies `completed`, on a `feature/` branch with a clean working tree. The workflow, retry limit and recovery steps are in [.claude/agents/README.md](.claude/agents/README.md); the logging and guard hooks in [.claude/hooks/README.md](.claude/hooks/README.md).

The hooks write the live tool log to `.claude/context/TOOLS_USED.md`, which Git ignores. The tracked [docs/task4/TOOLS_USED.md](docs/task4/TOOLS_USED.md) is a static excerpt of it and is not updated. The demonstration run is described in [docs/task4/INC-21-run.md](docs/task4/INC-21-run.md).

## Browser QA with Playwright MCP

`.mcp.json` configures the `playwright` MCP server for Claude Code, pinned to `@playwright/mcp@0.0.88`:

| Option | Effect |
|---|---|
| `--isolated` | The browser profile stays in memory; no cookies are kept between sessions. |
| `--secrets .qa/secrets.env` | A password is typed by its key name; the value is masked in responses and saved output. |

Set up once, from `frontend/`:

1. `npm run qa:init` creates the ignored `.qa/secrets.env` with random disposable passwords. **The MCP server does not start without this file.**
2. In Claude Code, approve the server if asked, then reconnect it with `/mcp`.
3. `claude mcp list` should report `playwright ... Connected`. The server needs a Playwright Chromium or Chrome installation; follow its message if the browser is missing.

To test, run `npm run qa:start` and leave it running; stop it from another terminal with `npm run qa:stop`. It serves http://localhost:5183 (API on 5090) with a new database `VeterinaryClinic_QA_<random>` and the administrator `qa.admin`, password key `QA_ADMIN_PASSWORD`. It needs SQL Server (`E2E_SQL_SERVER` overrides `.\SQLEXPRESS`), and it does not touch the development database. Stopping drops only the database that run created, recorded in `.qa/state.json`. If the runner was killed, `npm run qa:stop` cleans up.

`.claude/settings.json` denies agents reading or editing the secrets file. That rule does not stop a shell command, so the passwords are for the disposable QA database only. Browser output goes to the ignored `.playwright-mcp/`.

In development the Vite server forwards `/api` requests to `BACKEND_URL`, set in `.env.development`. Override it in `.env.development.local`, which is not tracked. Start the backend first to see a healthy result.
