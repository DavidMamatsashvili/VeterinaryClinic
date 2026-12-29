# Veterinary Clinic — Implementation Plan

Status of this document: implemented; all increments and the final-review fixes are complete (2026-12-28). Source of truth for behaviour: `TASK.md`. This plan does not add to or override it.

## 1. Project overview

A web application for the daily operations of a veterinary clinic: owners, pets, appointments, prescriptions, medications and payments. It must keep a full medical history per pet and provide a transparent appointment lifecycle (`TASK.md` §1). The project goal is also to learn the AI SDLC (`TASK.md` intro), so scope may change by user decision.

Roles (§2): Administrator / Reception, Veterinarian, Pet Owner (client record; login is open, OQ-6).

The plan has 20 feature increments and one refactoring increment (INC-03A). Each feature increment is a vertical slice where practical: schema, REST API, backend authorization, UI and tests together.

## 2. Repository and technology assessment

*Historical: the state before INC-01. `context/PROGRESS.md` describes the current state.*

### Verified facts

- Project documents and configuration: `TASK.md`, `CLAUDE.md` (root), `docs/Domains_Veterinary Clinic.pdf`, `context/PLAN.md`, `context/PROGRESS.md`, and under `.claude/`: agents (`planner.md`, `implementation.md`), rules (`backend.md`, `testing.md`, `configuration.md`), the `implement-increment` command, the `evaluate-plan` skill and their README files.
- `backend/` and `frontend/` exist and are empty.
- No application code, tests, dependency manifest, build configuration, CI configuration, `.gitignore` or project README exists.
- There is no `.git` directory in the project folder. A Git repository exists in the user's home directory and contains this folder. The session's Git status snapshot listed no commits and many untracked personal files (see R-2).
- `TASK.md` was compared with the source PDF during initial planning. No contradiction was found in roles, entities, lifecycle or functional requirements.

### Development machine

Reported as verified with the 2026-12-28 re-scoping request; the planner did not re-run these checks.

- .NET SDKs 8.0.410, 9.0.203 and 10.0.405 are installed.
- Node.js v24.12.0 and npm 11.6.2 are installed.
- The `SQLEXPRESS` SQL Server service is running. **Connecting to it has not been tested.**

### Not yet determined

- Authentication method: JWT or sessions (OQ-13).
- Backend test framework (chosen in INC-01).
- Build, format and test commands (none exist yet).
- Whether SSMS and the EF Core command-line tool are installed (not verified).

### Discrepancies found in project documents

- `TASK.md` §3 lists a single pet `photo`; §5.1 says the pet card shows `photos` (OQ-27).
- The user's frontend and test-tool decisions (§4.4) are not yet reflected elsewhere: `CLAUDE.md` and `.claude/rules/README.md` still describe the frontend as not decided, and `.claude/rules/testing.md` says no frontend test framework has been chosen. These do not contradict `TASK.md` §6, which only suggests React / Next.js. Until they are updated, §4.4 records the decisions.

## 3. Assumptions and open questions

A **blocking** question must be answered before the listed increment starts. A **non-blocking** question has a working default that applies until the user decides otherwise. Proposed defaults on blocking questions are suggestions to speed up the decision; they are not adopted until the user accepts them.

### 3.1 Questions from `TASK.md` §7 (answered or defaulted; see the table and §3.4)

| ID | Question | Type | Affects | Proposed default (not adopted) |
|---|---|---|---|---|
| OQ-1 | Rollback depth; can `Cancelled` be rolled back? (`Closed` is assumed final, even for administrators.) | Default applied (§3.4) | INC-17 | One step back; no rollback from `Cancelled` or `Closed`. |
| OQ-2 | What happens to payments when a `Paid` appointment is rolled back? | Default applied (§3.4) | INC-17 | Payments stay recorded unchanged. |
| OQ-3 | Which role may perform each forward transition? | Default applied (§3.4) | INC-09, INC-15 | Admin: check-in, cancel, paid, closed. Veterinarian: start, hold, resume, ready. |
| OQ-4 | Partial payments, overpayments, refunds? | Default applied (§3.4) | INC-14, INC-15 | Partial payments yes; overpayment rejected; no refunds. |
| OQ-5 | In which states can line items be edited? | Default applied (§3.4) | INC-12 | `InProgress` and `OnHold` only. |
| OQ-6 | Do pet owners log in? | **Resolved** 2026-12-28 (user) | INC-02 | Decision: no. Owners are records managed by staff. |
| OQ-7 | Vaccinations: separate record, or derived from vaccination services? | Default applied (§3.4) | INC-20 | None; this is a data model choice for the user. |
| OQ-8 | Weight: current value or history per visit? | **Resolved** 2026-12-28 (user) | INC-05, INC-08, INC-10 | Decision: a history. Each entry belongs to a date, and to a visit where there is one (`TASK.md` §5.1). |
| OQ-9 | Invoice: stored document or view of the total? | Default applied (§3.4) | INC-16 | View only. |
| OQ-10 | Working hours and double-booking checks? | Default applied (§3.4) | INC-08 | Neither. |
| OQ-11 | Medication stock tracked, or only consumption? | Default applied (§3.4) | INC-07, INC-12 | Consumption only. |
| OQ-12 | What does an employee's "rate" represent? | **Resolved** 2026-12-28 (user) | INC-03 | Decision: it is a rating from 1 to 5; fractions allowed; nothing is calculated from it. |
| OQ-13 | Authentication method: JWT or sessions? | **Resolved** 2026-12-28 (user) | INC-02, and through it all later increments | Decision: cookie sessions (HttpOnly cookie, CSRF protection, sign-out effective on the server). |

### 3.2 Additional open questions found during planning

| ID | Question | Type | Affects | Proposed or working default |
|---|---|---|---|---|
| OQ-14 | §4 requires a documented guard per edge but states only two (reason for cancel, zero balance for `Paid`). Are there others (e.g. doctor assigned before `InProgress`, diagnosis before `Ready`)? | Non-blocking | INC-08, INC-09 | Add no guards beyond those in `TASK.md` and the role check. Assigned doctor is optional at booking. |
| OQ-15 | After a rollback from `InProgress` or later to `CheckIn`, may the appointment be cancelled although treatment had started? What happens to its line items and payments? | Default applied (§3.4) | INC-17 | Proposed: an appointment that has ever been `InProgress` cannot be cancelled. |
| OQ-16 | In which states may payments be recorded, and how is a wrongly entered payment corrected? | Default applied (§3.4) | INC-14 | Proposed: record in `Ready` only; correction not supported until decided. |
| OQ-17 | §6 requires CRUD for all entities. What does "delete" (and "update") mean for appointments, payments, prescriptions, services, medications and employees without losing history? | Non-blocking | INC-03, INC-07, INC-08, INC-13, INC-14 | Appointments and payments: decided, never deleted (§3.5). Services, medications and employees: deactivated, not physically removed, as a working default not recorded in `TASK.md`. |
| OQ-18 | What happens to pets when an owner is soft-deleted? May an owner or pet with open appointments or unpaid balance be deleted? Do deleted records remain visible in history and search? | **Resolved for owners** 2026-12-28 (user); pets are OQ-31 | INC-04, INC-05, INC-08, INC-11 | Decision (`TASK.md` §5.1): owners are archived, never physically deleted; pets and history are kept and pets are not archived with them; no new appointments for an archived owner or their pets; archiving is blocked while the owner has open appointments; restoring gives the record back; history stays accessible to authorized staff. |
| OQ-19 | Can a pet be moved to another owner? If so, under which owner do its earlier appointments appear? | **Resolved** 2026-12-28 (user) | INC-05, INC-08, INC-11 | Decision: transfer is an explicit operation. Medical history and earlier appointments stay with the pet; an owner's timeline shows only the appointments booked under that owner, so each appointment keeps its owner. |
| OQ-31 | May a pet be deleted (archived) while it has open appointments, and where does an archived pet remain visible? | **Resolved** 2026-12-28 (user) | INC-05, INC-08 | Decision: as for owners. Archived, never physically deleted, restorable; not archivable while open appointments exist. |
| OQ-32 | Which appointments count as "open" and block archiving an owner? | Non-blocking | INC-08 | Every status except `Closed` and `Cancelled`, so a `Paid` but not yet closed appointment still blocks. |
| OQ-33 | May a pet with open appointments be transferred? Those appointments stay booked under the previous owner. | Non-blocking | INC-08 | Refuse the transfer while the pet has open appointments. |
| OQ-20 | Required fields, formats and uniqueness (phone, email, chip, service code, SKU)? | Non-blocking | INC-03, INC-04, INC-05, INC-07 | Require identifying fields and references; validate formats and non-negative numbers; enforce uniqueness only for login identifiers. |
| OQ-21 | Full permission matrix. May a veterinarian see appointments and history not assigned to them? | Non-blocking | INC-02 onwards | Follow §2 and deny anything not listed: Administrator manages records, catalogs, staff, appointments and payments; Veterinarian reads assigned appointments and the related pet's history, and writes clinical data on assigned appointments. |
| OQ-22 | Is every user an employee? How is the first administrator created? | **Resolved** 2026-12-28 (user) | INC-02 | Decision: every account belongs to one employee, which holds the role; not every employee needs an account. At startup, if no administrator exists, one is created from user secrets or environment variables. |
| OQ-23 | In which states can clinical fields, prescriptions, attachments and booking details be edited? | Default applied (§3.4) | INC-10, INC-13, INC-18 (also INC-08) | Proposed: no edits in `Closed` or `Cancelled`. INC-08 edits booking details in `Booking` only until answered. |
| OQ-24 | Discounts, taxes, manual price override, currency, fractional quantities? | Non-blocking | INC-07, INC-12, INC-14 | Single currency, two decimals; no discounts, taxes or override; positive decimal quantities. |
| OQ-25 | Must a prescription reference a catalog medication, and does it add a charge? | Non-blocking | INC-13 | Drug references the medication catalog; a prescription adds no charge (charges are line items). |
| OQ-26 | Allowed file types, size limits, storage, and who may remove files? | Default applied (§3.4) | INC-18, INC-19 | Proposed: images and PDF, size limit set in configuration, no removal until decided. |
| OQ-27 | One pet photo (§3) or several (§5.1)? | Default applied (§3.4) | INC-19 | Proposed: several. |
| OQ-28 | Is a screen or endpoint to read the audit log needed, and which "amount" changes must be logged? | Non-blocking | INC-09, INC-12, INC-14 | Record only, no viewing UI. Log appointment total changes (with line item changes) and recorded payments. |
| OQ-29 | Search matching rules? | Non-blocking | INC-06 | Case-insensitive partial match for names, phone and chip number. |
| OQ-30 | Should the project have its own Git repository instead of the one rooted at the home directory? | **Resolved** 2026-12-28 (user) | INC-01 | Decision: initialise the Git repository at the VeterinaryClinic project root, not in the home directory. |

### 3.3 Assumptions (unconfirmed)

| ID | Assumption | Source |
|---|---|---|
| A-1 | A line item stores its price when added; later price list changes do not alter historical totals. | `TASK.md` §8 |
| A-2 | Balance = appointment total − sum of its payments. | `TASK.md` §8 |
| A-3 | A pet's medical record and history are its appointments with their clinical fields, line items, prescriptions and attachments. An owner's visit history is the appointments of their pets. | Planner |
| A-4 | A line item's price is the service price or the medication sale price. The performer is an employee. | Planner |
| A-5 | One clinic, one time zone, English user interface. | Planner |
| A-6 | "Maintains the schedule" (§2) is met by setting date, time and doctor on appointments and listing them with filters, subject to OQ-10. | Planner |
| A-7 | An appointment with a total of zero has a zero balance and may move to `Paid`. | Planner, literal reading of §4 |
| A-8 | Local development uses the `SQLEXPRESS` instance with Windows authentication, so no database password is needed. | Working default; not a user decision. The user was told and did not object. |
| A-9 | The employee rating is an optional value from 1 to 5 with at most one decimal place (for example 4.5), entered by an administrator. Nothing is calculated from it, and there is no payroll, salary or performance evaluation. | User (rating 1 to 5); optional and one decimal are working defaults |
| A-10 | A "doctor" is an active employee with the Veterinarian role, with or without a sign-in account. | Working default (INC-03) |
| A-11 | "Password reset" means an administrator sets a new password. There is no e-mail or self-service reset. | Working default (INC-03) |
| A-12 | An employee and their account share one active state: deactivating the employee deactivates the account. | Working default (INC-03) |
| A-13 | An archived owner is left out of the normal list. Administrators can list archived owners and view them, but not edit them until they are restored. | Working default (INC-04) |
| A-14 | An owner requires a full name and a phone number of 5 to 15 digits (spaces, `+`, `(`, `)`, `.` and `-` allowed). Email is optional. Neither phone nor email must be unique (OQ-20). | Working default (INC-04) |
| A-15 | A new pet cannot be registered under, or transferred to, an archived owner. | Working default (INC-05) |
| A-16 | A pet requires a name, species, sex (female, male or unknown) and owner. Breed, date of birth, coloring and chip or tattoo number are optional, and the chip number need not be unique (OQ-20). | Working default (INC-05) |
| A-17 | Weight is in kilograms, up to three decimals, more than 0 and at most 2000, dated between the date of birth and today. The current weight is that of the latest date, or the later entry of that day. | Working default (INC-05) |
| A-18 | Weight history is add-only: a correction is a new entry, and entries are not edited or removed. | Working default (INC-05) |
| A-19 | An archived pet is read-only until restored and is listed separately on its owner's card, like archived owners (A-13). | Working default (INC-05) |
| A-20 | Only administrators use the pet screens until veterinarians have assigned appointments (OQ-21). | Working default (INC-05) |

### 3.4 Defaults applied in INC-06 to INC-20

Confirmed by the user on 2026-12-28 after the final review, as changed by §3.5.

| Topic | Default |
|---|---|
| Who takes each step (OQ-3) | Administrator: check in, cancel, mark paid, close. Assigned veterinarian: start, hold, resume, ready. |
| Schedule (OQ-10) | No working-hours checks. One veterinarian's appointments cannot overlap; an appointment lasts 30 minutes unless set otherwise (5 to 480). |
| Editing (OQ-5, OQ-23) | Booking details in Booking; doctor until treatment starts; line items in InProgress and OnHold; clinical record, prescriptions, attachments and visit weight from check-in until Closed or Cancelled. |
| Payments (OQ-4, OQ-16) | Recorded by an administrator in Ready, partial allowed, never above the balance, no correction or refund. The total cannot be lowered below what was paid. |
| Rollback (OQ-1, OQ-2, OQ-15) | Administrator only, one step, never from Closed or Cancelled; payments stay; a started visit can be cancelled only if nothing was recorded. |
| Invoice (OQ-9) | A view of the appointment from Ready onwards, not a stored document. |
| Medication stock (OQ-11) | Not tracked; only consumption. |
| Vaccinations (OQ-7) | Derived from line items whose service was marked as a vaccination when added. |
| Catalogs (OQ-20) | Service codes and SKUs are unique. |
| Files (OQ-26, OQ-27) | JPEG, PNG and PDF up to 10 MB, kept on disk and never removed; a pet may have several photos. |
| Transfer (OQ-32, OQ-33) | Open means not Closed and not Cancelled; a pet with open appointments cannot be transferred. |

### 3.5 Decisions after the final review (user)

- A wrong payment is corrected by a separate reversal entry with a reason, made by an administrator while the appointment is Ready (a Paid one is rolled back first). Original payments are never edited or deleted.
- An error found after Closed leaves the appointment Closed; an administrator records a correction note.
- Appointments, payments and uploaded files are never permanently deleted. This is an approved exception to the CRUD requirement of §6.
- Veterinarians receive no financial data: no purchase or sale prices, service prices, payments, totals or balances.
- A veterinarian sees a pet and its full medical history only through an appointment assigned to them that is not cancelled.
- An administrator can cancel a mistakenly started visit (InProgress, OnHold, or CheckIn after a rollback) with a reason, if no clinical record, item, prescription, attachment, weight or payment has been recorded.
- Clinical entries, prescriptions, attachments and visit weights cannot be made before check-in.
- Appointments of one veterinarian cannot overlap.

Working defaults added with them: a failed sign-in limit of 5 with a 15-minute lockout; a doctor who can no longer treat may be replaced during treatment.

## 4. Architecture and domain decisions

### 4.1 Confirmed by `TASK.md`

- Web UI, REST backend, relational database (§6).
- Indexes on owner phone, chip number and pet name (§6).
- One state machine service holding all transition rules with a documented guard per edge; backend enforcement (§4).
- Backend-calculated totals (§5.4); JWT or sessions with backend RBAC (§5.6); audit log of status and amount changes (§5.7); soft delete of owners and pets (§5.1).
- Mandatory technology (§6): C#, ASP.NET Core Web API, .NET, Microsoft SQL Server, administered with SSMS.
- Preferred technology (§6): Entity Framework Core. This plan adopts it.

### 4.2 Proposed (from `CLAUDE.md` guidance and planner judgement)

- Separate presentation, application, domain and infrastructure responsibilities; keep business rules out of controllers and UI components.
- Status is changed only through the state machine service. General update operations cannot write it.
- Audit entries are written in the same transaction as the change they describe and are not editable through the API.
- Money is stored and calculated as fixed-point decimal, never binary floating point.
- Authorization denies by default; each endpoint declares who may use it.
- Schema changes are made through versioned migrations.
- No foreign key cascade may physically delete appointments or medical data.

### 4.3 Transition table

| Edge | Guard stated in `TASK.md` | Role | Built in |
|---|---|---|---|
| `Booking → CheckIn` | None | OQ-3 | INC-09 |
| `CheckIn → InProgress` | None (OQ-14) | OQ-3 | INC-09 |
| `InProgress → OnHold` | None | OQ-3 | INC-09 |
| `OnHold → InProgress` | None | OQ-3 | INC-09 |
| `InProgress → Ready` | None (OQ-14) | OQ-3 | INC-09 |
| `Booking → Cancelled` | Reason required | OQ-3 | INC-09 |
| `CheckIn → Cancelled` | Reason required | OQ-3 | INC-09 |
| `InProgress`, `OnHold → Cancelled` | Reason; nothing clinical recorded | Administrator | Final review |
| `Ready → Paid` | Balance is zero | OQ-3 | INC-15 |
| `Paid → Closed` | None | OQ-3 | INC-15 |
| Rollbacks | Audit entry required | Administrator only | INC-17 (OQ-1, OQ-2, OQ-15) |

`Closed` has no outgoing edge. Any pair not listed is rejected.

### 4.4 Technology and project structure

**Decided by the user (2026-12-28):**

| Path | Content |
|---|---|
| `frontend/` | React + TypeScript + Vite application, tested with Vitest. |
| `backend/` | ASP.NET Core Web API in C# on .NET 10, including the solution file. |
| Project root | Shared project-level files: `TASK.md`, `CLAUDE.md`, `context/`, `docs/`, `.claude/`. |

- Frontend and backend are separate applications with their own dependencies and configuration.
- No React files go in `backend/`; no .NET files go in `frontend/`.
- The Git repository is initialised at the VeterinaryClinic project root, not in the home directory.

**Proposed by the planner (not user decisions; may be changed):**

- Backend layout: one API project in `backend/src/`, with presentation, application, domain and infrastructure responsibilities separated by folder, and one test project in `backend/tests/`.
- Backend test framework: xUnit.
- Frontend package manager: npm.
- In local development the Vite dev server forwards API requests to the backend. Revisit with the OQ-13 decision.

### 4.5 Backend architecture

**Decided by the user (2026-12-28):** the Repository Pattern with interfaces and dependency injection is mandatory for the backend (`TASK.md` §6). `.claude/rules/backend.md` holds the folder, dependency and persistence rules.

**Decided by the user (2026-12-28):** `IUnitOfWork` coordinates saving and transactions across repositories. Database-specific locking stays inside the Infrastructure implementations; `IUnitOfWork` is not a locking abstraction.

## 5. Risks and mitigations

| ID | Risk | Impact | Mitigation |
|---|---|---|---|
| R-1 | **Closed** 2026-12-28. The stack was undecided. Backend and database are set by `TASK.md` §6, frontend and structure by §4.4. The remaining authentication choice (OQ-13) blocks INC-02. | None | No further action. |
| R-2 | Until the project repository is initialised, the Git root is the home directory. A broad `git add` could commit SSH keys, tokens and personal files. | High | OQ-30 is decided. INC-01 initialises the repository first and verifies its root before anything is staged; do not run `git add` before then. |
| R-3 | Many open questions; late answers cause schema rework. | High | Answer blocking questions before the affected increment; open items are isolated in separate increments where possible. |
| R-4 | Transition logic spreads across handlers or UI. | High | Single service (INC-09); exhaustive state-pair tests. |
| R-5 | Soft delete or cascades hide or destroy history. | High | No physical cascades; tests that history survives deletion (INC-04, INC-05, INC-11). |
| R-6 | Concurrent requests bypass guards (e.g. a payment or line item changes while moving to `Paid`). | Medium | Transaction or version check around guard evaluation and write (INC-09, INC-14, INC-15). |
| R-7 | Rounding errors leave a non-zero balance. | Medium | Fixed-point money; rounding tests. |
| R-8 | An endpoint is added without authorization. | High | Deny by default; per-role tests in every increment. |
| R-9 | Unsafe file upload or unauthorised file download. | High | Type and size validation, server-generated names, authorised downloads only (INC-18, INC-19). |
| R-10 | Secrets or personal data committed or logged. | High | Uncommitted local configuration, `.gitignore`, no passwords or tokens in logs. |
| R-11 | The `SQLEXPRESS` connection is untested: sign-in with Windows authentication, encryption settings or the right to create a database may fail. | Medium | Verify the connection early in INC-01; report a failure instead of switching server or authentication mode without a decision. |
| R-12 | Moving to repositories (INC-03A) breaks sign-in or concurrency behaviour that depends on the order of database operations. | Medium | No behaviour change in the refactoring; keep the existing tests, including the race and administrator-lock tests, and confirm they can still fail. |

## 6. Increment plan

Common to every increment: backend validation, backend authorization for each new endpoint, automated tests run with their results checked, and documented commands kept current. "REST" and "UI" steps use the technology and structure in §4.1 and §4.4. Backend work follows §4.5: each increment adds the repository and service interfaces, implementations, registrations and entity configurations it needs, and its "endpoints" are controllers that call a service. Increments run in ID order unless dependencies allow otherwise.

### INC-01 — Project foundation

- **Status:** completed
- **Goal:** A runnable, testable skeleton of web UI, REST backend and relational database.
- **Requirements covered:** §6 web UI, REST API, relational database (setup only); §6 technology decisions (C#, ASP.NET Core Web API, .NET, Microsoft SQL Server, SSMS, EF Core preferred).
- **Scope and outputs:** Git repository at the project root with ignore rules; in `backend/`, the solution file, Web API project on .NET 10, database connection, EF Core migrations and test project; in `frontend/`, a React + TypeScript + Vite application with Vitest; setup and run instructions. No domain entities, authentication or business features.
- **Dependencies:** Increments: none. Blocking questions: none (OQ-30 resolved; OQ-13 now concerns only authentication and affects INC-02). Decisions: §4.4. Working default: A-8.
- **Implementation steps:**
  1. Initialise a Git repository at the VeterinaryClinic project root. Confirm that `git rev-parse --show-toplevel` returns that folder before staging anything.
  2. Add ignore rules for .NET build output, frontend dependencies and build output, and local environment and secret files.
  3. In `backend/`, create the solution file, the ASP.NET Core Web API project targeting .NET 10 and the test project (layout in §4.4).
  4. Add EF Core with the SQL Server provider. Read the connection string from configuration; for local development it targets `SQLEXPRESS` with Windows authentication (A-8). It holds no password, so it may be a tracked development default that user secrets or environment variables can override. Verify the connection (R-11).
  5. Add a health endpoint that checks database connectivity. Declare it anonymous explicitly and return no connection details.
  6. Add an initial EF Core migration and make the migration tool available through a documented, repeatable step.
  7. In `frontend/`, create the React + TypeScript + Vite shell that calls the health endpoint and shows the result, with the backend address taken from frontend configuration.
  8. Add the backend test project's first test and set up Vitest with one test.
  9. Document prerequisites (.NET 10 SDK, Node.js, npm, SQL Server, SSMS) and the run, migration, build and test commands. Record the verified commands in `CLAUDE.md` and the chosen test frameworks in `.claude/rules/testing.md`.
- **Completion criteria:**
  - The Git repository root is the VeterinaryClinic folder, and no file outside it is staged or tracked.
  - All .NET files, including the solution file, are in `backend/`; all React files are in `frontend/`; neither contains the other's files; shared project files stay in the root.
  - The backend targets .NET 10.
  - Starting from only the files Git would include (no build output or installed dependencies), the documented commands restore and build both applications, apply migrations to an empty database on `SQLEXPRESS`, start both and run both test suites without errors.
  - The UI shows the backend health result, and the health endpoint reports failure when the database is unreachable.
  - Build output, installed dependencies and local secret files are ignored by Git; no credential is in a tracked file.
- **Testing requirements:** Backend health endpoint tests against SQL Server (not the EF Core in-memory provider) for reachable and unreachable database; one Vitest smoke test.

### INC-02 — Authentication and role-based access

- **Status:** completed
- **Goal:** Staff can sign in, and the backend enforces roles.
- **Requirements covered:** §5.6 authentication (JWT or sessions) and backend RBAC; §2 Administrator and Veterinarian roles.
- **Scope and outputs:** User accounts linked to a minimal employee identity, sign-in and sign-out, authorization mechanism, first-administrator setup, sign-in screen.
- **Dependencies:** Increments: INC-01. Blocking questions: none (OQ-6, OQ-13 and OQ-22 resolved). Non-blocking: OQ-21.
- **Implementation steps:**
  1. Add the account and minimal employee schema with salted password hashing from an established library. Each account belongs to exactly one employee, which holds the role (Administrator or Veterinarian). No owner accounts.
  2. Implement cookie sessions with expiry: HttpOnly, SameSite, Secure outside local development, and server-side invalidation on sign-out.
  3. Protect state-changing requests against CSRF.
  4. Add deny-by-default authorization with role declarations.
  5. At startup, if no administrator exists, create one from user secrets or environment variables; never from tracked files.
  6. Add the sign-in UI and role-aware navigation.
- **Completion criteria:** Unauthenticated calls to protected endpoints return 401; a wrong role returns 403; a session cookie is rejected after sign-out or expiry; a state-changing request without a valid CSRF token is rejected; passwords are stored only as hashes; no password or session value appears in logs.
- **Testing requirements:** Valid and invalid sign-in, expired, invalid and signed-out session, CSRF rejection, first-administrator creation (created once, not duplicated), and allow and deny cases for each role.

### INC-03 — Employee management

- **Status:** completed
- **Goal:** Administrators manage employees and their sign-in accounts.
- **Requirements covered:** §5.3 manage employees; §5.3 employee accounts (create, assign role, reset password, activate and deactivate, no password retrieval); §3 Employee (role, rating, specialization); §6 CRUD with validation.
- **Scope and outputs:** Employee and account API and screens; a doctor lookup for later appointment assignment. No salary, payroll or rating calculations; no self-service password change or reset; no physical deletion (OQ-17).
- **Dependencies:** Increments: INC-02 (completed). Blocking questions: none (OQ-12 deferred by the user). Non-blocking: OQ-17, OQ-20, OQ-21. Assumptions: A-9 to A-12.
- **Implementation steps:**
  1. Extend the employee schema with rating, specialization and an active marker through a migration that keeps existing employees active.
  2. Add create, read, update, activate and deactivate endpoints with validation, restricted to administrators.
  3. Add account creation (with a new employee, or later for an employee without one) and administrator password reset. Passwords follow the INC-02 rules and are stored only as hashes.
  4. Reject sign-in and existing sessions of deactivated employees; deactivation and password reset end the account's other sessions.
  5. Prevent administrators from losing access: nobody changes their own role or deactivates themself, and at least one active administrator with an account always remains, also under concurrent requests.
  6. Add the doctor lookup (A-10).
  7. Add list and form screens, shown to administrators only.
- **Completion criteria:** An administrator can create, view, edit, deactivate and reactivate an employee, create an account with either role and reset its password; a deactivated employee cannot sign in, loses existing sessions and is not offered by the doctor lookup; after a reset the old password and earlier sessions of that account no longer work; no response or log contains a password or hash; other roles are denied every employee endpoint; the last active administrator cannot be removed; a change whose administrator lock is not granted answers 409 and changes nothing.
- **Testing requirements:** Validation, CRUD, account creation, password reset, deactivation and reactivation, administrator safeguards including concurrent requests and refused locks, migration of existing rows, secret logging and per-role authorization tests; frontend tests for the employee screens.

### INC-03A — Backend architecture refactoring

- **Status:** completed (approved by the user 2026-12-28)
- **Goal:** Existing backend code follows the mandatory architecture, so that later increments build on one structure.
- **Requirements covered:** §6 architecture (Repository Pattern, interfaces, dependency injection). No business requirement changes.
- **Scope and outputs:** The backend code of INC-01 to INC-03. No change to the HTTP API, database schema, behaviour or frontend.
- **Dependencies:** Increments: INC-03. Blocking questions: none.
- **Implementation steps:**
  1. Add `IUnitOfWork` and repository interfaces for employees, accounts and sessions, with their Entity Framework Core implementations.
  2. Add service interfaces and move the services to `Application/Services/`, depending only on those interfaces. Move the first-administrator setup the same way, including its database readiness check.
  3. Move SQL Server specifics into Infrastructure: the application lock into the employee repository, unique-violation detection and transactions into the unit of work.
  4. Make the controllers and session validation depend on service interfaces, and move ending the previous session at sign-in from the controller into the service.
  5. Move the entity mappings into configuration classes.
  6. Register interfaces with Scoped lifetime, and remove the "Existing code" section of `.claude/rules/backend.md` and the matching note in `README.md`.
  7. Before moving code, add tests for existing behaviour that the refactoring touches and the tests did not cover.
- **Completion criteria:** Nothing in `Application/` or `Presentation/` refers to `ClinicDbContext`, Entity Framework Core or SQL Server types; controllers and services receive only interfaces for services and repositories; no repository saves changes; the existing tests pass, changed only where they name moved types; there are no pending model changes.
- **Testing requirements:** The existing backend tests as regression tests, with the race, administrator-lock and last-administrator tests shown to still fail when their safeguard is removed.

### INC-04 — Owner management

- **Status:** completed
- **Goal:** Manage owner records, with archiving instead of deletion.
- **Requirements covered:** §5.1 create, view, update, delete owners with validation; owner list and basic owner card; soft delete; owner archival: never physically deleted, restorable. §3 Owner (full name, phone, email). §6 phone index.
- **Scope and outputs:** Owner schema, API, list and card, for administrators (OQ-21). Pets appear in INC-05; timeline in INC-11.
- **Not in this increment, because the records do not exist yet:** blocking archiving while appointments are open and refusing appointments for archived owners (INC-08); pet transfer (INC-05); access to history (INC-11, INC-13).
- **Dependencies:** Increments: INC-02, INC-03A (completed). Blocking questions: none (OQ-18 resolved for owners). Non-blocking: OQ-20, OQ-21. Assumptions: A-13, A-14.
- **Implementation steps:**
  1. Add the owner table with an archive timestamp and phone index.
  2. Add list, view, create, update, archive (`DELETE`) and restore endpoints with validation, following §4.5.
  3. Leave archived owners out of the normal list; offer them separately; refuse changes to them.
  4. Add list, card and form screens with archive and restore.
- **Completion criteria:** An administrator can create, view, edit, archive and restore an owner from the UI; an archived owner leaves the normal list, stays listed as archived, can be viewed but not edited, and keeps its row and data; restoring returns it unchanged; no operation physically deletes an owner; invalid input returns field-level errors; other roles are denied; the phone index exists in a migration.
- **Testing requirements:** Validation, CRUD, archive and restore (row and data retained), index, and per-role authorization tests; frontend tests for the owner screens.

### INC-05 — Pet management

- **Status:** completed
- **Goal:** Manage pets belonging to owners, with their weight history.
- **Requirements covered:** §5.1 CRUD pets with validation; owner card shows pets; pet card shows weight and its history; soft delete with restore; explicit ownership transfer; archiving an owner leaves pets untouched. §3 Pet attributes except photo; one owner per pet. §6 chip and pet name indexes.
- **Scope and outputs:** Pet and weight schema, API, pet card and form, transfer operation, for administrators (A-20). Photos in INC-19; history in INC-11; vaccinations in INC-20.
- **Not in this increment, because appointments do not exist yet:** blocking archiving while appointments are open and linking weight entries to visits (INC-08, INC-10); veterinarian access (INC-08, INC-10).
- **Dependencies:** Increments: INC-04 (completed). Blocking questions: none (OQ-8, OQ-19, OQ-31 resolved). Non-blocking: OQ-20, OQ-21. Decision: OQ-18. Assumptions: A-15 to A-20.
- **Implementation steps:**
  1. Add the pet table with a required owner reference, species limited to dog, cat or other, archive timestamp and both indexes, and the weight entry table. No cascading deletes.
  2. Add register, view, update, archive (`DELETE`) and restore endpoints, and the list of an owner's pets, following §4.5.
  3. Add a separate transfer operation; the general update cannot change the owner.
  4. Add endpoints to add and list weight entries.
  5. Add pet card and form; list pets on the owner card, including an archived owner's card.
- **Completion criteria:** Every pet has exactly one existing owner; archiving retains the pet and its weights, and restoring returns it; archiving or restoring an owner changes no pet; the owner changes only through the transfer operation, to an active owner, and the weight history stays with the pet; the card shows the current weight and the dated history; the owner card lists active pets and can list archived ones; both indexes exist in migrations.
- **Testing requirements:** Validation (species, owner, dates, weight), archive and restore, pets unchanged by owner archiving, transfer and its refusals, weight history, indexes, no cascading delete, authorization; frontend tests for the pet screens.

### INC-06 — Search

- **Status:** completed
- **Goal:** Find owners and pets quickly.
- **Requirements covered:** §5.5 search by owner full name, phone, pet name, chip number.
- **Scope and outputs:** Search endpoint and search UI linking to owner and pet cards.
- **Dependencies:** Increments: INC-05. Blocking questions: none. Non-blocking: OQ-21, OQ-29.
- **Implementation steps:**
  1. Add the search endpoint over the four fields.
  2. Leave archived owners out of results (A-13). Their pets are not archived with them, so they remain findable.
  3. Add the search UI with an empty-result state.
- **Completion criteria:** Each of the four fields returns the expected record from test data; results respect deletion visibility and role permissions.
- **Testing requirements:** One positive case per field, partial and case variants, no match, deleted records, authorization.

### INC-07 — Service and medication catalogs

- **Status:** completed
- **Goal:** Administrators manage the price list and medications.
- **Requirements covered:** §5.3 manage services and medications; §3 Service (code, name, duration, price) and Medication (SKU, name, dosage form, purchase price, sale price); §6 CRUD with validation.
- **Scope and outputs:** Two catalog schemas, APIs and screens.
- **Dependencies:** Increments: INC-02. Blocking questions: OQ-11. Non-blocking: OQ-17, OQ-20, OQ-24.
- **Implementation steps:**
  1. Add both tables with fixed-point prices and an active marker.
  2. Add create, read, update and deactivate endpoints with validation.
  3. Add list and form screens.
  4. If OQ-11 requires stock tracking, re-plan with Mode 3 before building it.
- **Completion criteria:** Both catalogs are manageable by administrators; negative prices are rejected; deactivated entries remain readable and are not offered for new use.
- **Testing requirements:** CRUD, validation, deactivation and authorization tests.

### INC-08 — Appointment booking and appointment table

- **Status:** completed
- **Goal:** Book appointments and find them.
- **Requirements covered:** §5.2 appointment table by status with date, doctor and pet filters; recording of the complaint. §3 Appointment (date and time, pet, complaint, status, responsible administrator, assigned doctor). §2 opens appointments, maintains schedule, veterinarian sees assigned appointments.
- **Scope and outputs:** Appointment schema and API, booking form, appointment table, appointment detail page. New appointments are `Booking`.
- **Dependencies:** Increments: INC-03, INC-05. Blocking questions: OQ-10. Non-blocking: OQ-14, OQ-17, OQ-21, OQ-23, OQ-32, OQ-33. Decisions: OQ-18, OQ-19, OQ-31.
- **Implementation steps:**
  1. Add the appointment table with status limited to the eight states of §4.
  2. Add create, read and update endpoints; status is set by the server and not accepted as input.
  3. Restrict veterinarians to assigned appointments.
  4. Add the table with status, date, doctor and pet filters.
  5. Add booking form and detail page.
  6. Refuse booking for an archived pet or a pet whose owner is archived, and refuse archiving an owner or pet with open appointments (OQ-32); neither may be bypassed by booking and archiving at the same time.
  7. Store on each appointment the owner it is booked under (OQ-19). Apply the OQ-33 rule to transfers.
  8. Let veterinarians view the pet card and weight history of pets on their assigned appointments (OQ-21).
- **Completion criteria:** A booked appointment appears as `Booking`; each filter and their combination return correct results; a veterinarian sees only assigned ones; client-supplied status has no effect; no appointment can be booked for an archived pet, or for an archived owner's pet until the pet is transferred to an active owner or the owner is restored; an owner or pet with open appointments cannot be archived, also under concurrent requests; each appointment keeps its owner after a transfer; a veterinarian can view only the pets of assigned appointments.
- **Testing requirements:** Creation validation (unknown or deleted pet, archived owner, non-doctor assignee), archiving with open and finished appointments, concurrent booking and archiving, filters, update restrictions, role visibility.

### INC-09 — State machine up to Ready, with status audit

- **Status:** completed
- **Goal:** Move appointments through treatment and cancellation under one set of rules.
- **Requirements covered:** §4 forward transitions up to `Ready`, `OnHold` pause and resume, cancellation before `InProgress` with reason, no skipping, single state machine service with guards, backend enforcement. §5.2 status changes. §5.7 who changed status and when.
- **Scope and outputs:** State machine service (seven edges in §4.3), transition endpoint, audit log, action buttons.
- **Dependencies:** Increments: INC-08. Blocking questions: OQ-3. Non-blocking: OQ-14, OQ-28.
- **Implementation steps:**
  1. Define edges, allowed roles and guards in one place, with each guard documented.
  2. Add the audit log table (actor, time, appointment, old and new value).
  3. Add the transition endpoint; write status and audit entry atomically.
  4. Protect against concurrent transitions.
  5. Store the cancellation reason.
  6. Show only permitted actions in the UI.
- **Completion criteria:** All seven edges work for permitted roles; every other state pair is rejected with no change; cancel without a reason is rejected; each success creates exactly one audit entry; no other code path writes status.
- **Testing requirements:** Table-driven tests over all state pairs, role tests per edge, reason guard, audit content, failed transition leaves no entry, concurrent attempt.

### INC-10 — Clinical record entry

- **Status:** completed
- **Goal:** Veterinarians record the findings of a visit.
- **Requirements covered:** §5.2 complaint, anamnesis, diagnosis, examination notes; §2 veterinarian records diagnosis and fills in the medical record.
- **Scope and outputs:** Clinical fields on the appointment, API and UI section; weight entries for the visit.
- **Dependencies:** Increments: INC-09. Blocking questions: OQ-23. Non-blocking: OQ-21.
- **Implementation steps:**
  1. Add the clinical fields.
  2. Add update endpoints enforcing role, assignment and editable states.
  3. Add the clinical section to the appointment page.
  4. Link weight entries to a visit and let the assigned veterinarian record one (OQ-8).
- **Completion criteria:** A weight recorded at a visit appears in the pet's history with that visit; the assigned veterinarian can save and reread all four fields; edits outside permitted states or by unpermitted users are rejected.
- **Testing requirements:** Persistence, editability per state, assigned versus unassigned veterinarian, authorization.

### INC-11 — Medical history and visit timeline

- **Status:** completed
- **Goal:** Show the history of a pet and of an owner.
- **Requirements covered:** §5.1 pet card with full medical history; owner card with appointment timeline. §1 full medical history. §3 owner visit history.
- **Scope and outputs:** History queries, pet card history, owner card timeline. INC-12, INC-13 and INC-18 add their data to these views.
- **Dependencies:** Increments: INC-10. Blocking questions: none. Non-blocking: OQ-21.
- **Implementation steps:**
  1. Add history endpoints ordered by appointment date, including status.
  2. Add both views with links to appointment details.
  3. Keep history readable for archived owners and soft-deleted pets (OQ-18), with all visits in the pet's history and, on an owner's timeline, only those booked under that owner (OQ-19).
- **Completion criteria:** All appointments of a pet or owner appear in date order with status and clinical data; history remains retrievable by authorized staff after archiving, soft delete and transfer.
- **Testing requirements:** Ordering, multiple pets per owner, archived, soft-deleted and transferred records, role visibility.

### INC-12 — Line items, totals and amount audit

- **Status:** completed
- **Goal:** Record services and medications on an appointment with a server-calculated total.
- **Requirements covered:** §5.2 add services and medications with total calculation; §5.4 backend total; §3 LineItem (service or medication, quantity, price, performer); §2 medication consumption; §5.7 amount changes.
- **Scope and outputs:** Line item schema and API, total, appointment form section, amount audit entries.
- **Dependencies:** Increments: INC-07, INC-09, INC-11. Blocking questions: OQ-5, OQ-11. Non-blocking: OQ-21, OQ-24, OQ-28.
- **Implementation steps:**
  1. Add the line item table with a stored price (A-1, A-4).
  2. Add create, read, update and remove endpoints enforcing editable states.
  3. Calculate the total on the server only.
  4. Audit each change of total atomically with the change.
  5. Add the form section and show items in history.
- **Completion criteria:** Total equals the sum of quantity times stored price under documented rounding; client totals are ignored; later catalog price changes do not alter existing items; each total change has an audit entry.
- **Testing requirements:** Calculation and rounding, price snapshot, editability per state, audit, authorization.

### INC-13 — Prescriptions

- **Status:** completed
- **Goal:** Record prescriptions on an appointment.
- **Requirements covered:** §3 Prescription (drug, dosage, frequency, course duration, appointment); §5.2 add prescriptions; §2 veterinarian records prescriptions; §6 CRUD with validation.
- **Scope and outputs:** Prescription schema, API, form section, display in history.
- **Dependencies:** Increments: INC-07, INC-11. Blocking questions: OQ-23. Non-blocking: OQ-17, OQ-21, OQ-25.
- **Implementation steps:**
  1. Add the prescription table linked to appointment and drug.
  2. Add endpoints enforcing role, assignment and editable states.
  3. Add the form section and history display.
- **Completion criteria:** The assigned veterinarian can manage prescriptions in permitted states; they appear in the pet's history, also after the owner is archived (OQ-18), and do not change the total (OQ-25 default).
- **Testing requirements:** Validation, editability, authorization, history display, total unchanged.

### INC-14 — Payments and balance

- **Status:** completed
- **Goal:** Record payments and show the balance.
- **Requirements covered:** §5.4 payments recorded against an appointment; §3 Payment (amount, date, appointment); §5.7 amount changes.
- **Scope and outputs:** Payment schema, API, server-calculated balance (A-2), payment UI.
- **Dependencies:** Increments: INC-12. Blocking questions: OQ-4, OQ-16. Non-blocking: OQ-17, OQ-21, OQ-24, OQ-28.
- **Implementation steps:**
  1. Add the payment table with fixed-point amount.
  2. Add record and read endpoints applying the OQ-4 and OQ-16 rules.
  3. Calculate the balance on the server.
  4. Audit each payment atomically.
  5. Add the payment section to the appointment page.
- **Completion criteria:** Balance equals total minus payments; invalid amounts and disallowed states are rejected; each payment has an audit entry; only permitted roles record payments.
- **Testing requirements:** Balance cases allowed by OQ-4, validation, states, audit, concurrent payments, authorization.

### INC-15 — Paid and Closed transitions

- **Status:** completed
- **Goal:** Complete the normal lifecycle.
- **Requirements covered:** §4 `Ready → Paid` only with zero balance, `Paid → Closed`, `Closed` terminal; §5.2 status changes; §5.7.
- **Scope and outputs:** The two remaining edges in the state machine and their UI actions.
- **Dependencies:** Increments: INC-14. Blocking questions: OQ-3, OQ-4.
- **Implementation steps:**
  1. Add both edges and the zero-balance guard to the state machine service.
  2. Evaluate the guard in the same transaction as the status write.
  3. Verify that data changes permitted by OQ-5, OQ-16 and OQ-23 cannot leave a `Paid` or `Closed` appointment with a non-zero balance.
  4. Add UI actions.
- **Completion criteria:** `Paid` is rejected for any non-zero balance, positive or negative; succeeds at zero; `Closed` has no outgoing transition; the whole path from `Booking` to `Closed` works.
- **Testing requirements:** Positive, negative and zero balance (including A-7), full state-pair table, end-to-end lifecycle, concurrency, audit.

### INC-16 — Invoice

- **Status:** completed
- **Goal:** Administrators can issue an invoice for an appointment.
- **Requirements covered:** §2 Administrator issues invoices.
- **Scope and outputs:** An invoice showing line items, total, payments and balance. Its form depends on OQ-9; a stored document would require re-planning.
- **Dependencies:** Increments: INC-14. Blocking questions: OQ-9.
- **Implementation steps:**
  1. Apply the OQ-9 decision.
  2. Provide invoice data from backend-calculated values.
  3. Add the invoice screen for administrators.
- **Completion criteria:** Invoice values match the appointment's items, total, payments and balance; other roles are denied.
- **Testing requirements:** Content accuracy and authorization; immutability tests if invoices are stored.

### INC-17 — Administrator status rollback

- **Status:** completed
- **Goal:** Administrators can reverse a status under audit.
- **Requirements covered:** §4 only administrators roll back, every rollback is audited, `Closed` terminal; §2 performs status rollbacks; §5.7.
- **Scope and outputs:** Rollback edges in the state machine, endpoint and UI action.
- **Dependencies:** Increments: INC-15. Blocking questions: OQ-1, OQ-2, OQ-15.
- **Implementation steps:**
  1. Document the approved rollback edges and guards.
  2. Add them to the state machine service, separate from forward edges.
  3. Apply the decided payment and cancellation behaviour.
  4. Audit each rollback so it is distinguishable from a forward transition.
  5. Add the administrator action.
- **Completion criteria:** Only approved rollback edges work and only for administrators; `Closed` cannot be rolled back; every rollback is audited; no payment or medical data is lost.
- **Testing requirements:** All state pairs per role, audit content, payment behaviour, cancellation after rollback.

### INC-18 — Appointment attachments

- **Status:** completed
- **Goal:** Attach photos, scans and test results to appointments.
- **Requirements covered:** §5.2 file attachments; §3 attached files.
- **Scope and outputs:** File storage, metadata, upload and download endpoints, UI, links in history.
- **Dependencies:** Increments: INC-11. Blocking questions: OQ-23, OQ-26. Non-blocking: OQ-21.
- **Implementation steps:**
  1. Choose storage in line with OQ-26 and record it.
  2. Add metadata schema and upload with type and size validation and server-generated names.
  3. Add authorised download.
  4. Show attachments on the appointment and in history.
- **Completion criteria:** Permitted files can be uploaded and retrieved unchanged; disallowed type or size is rejected; unauthorised download is denied; uploaded files are not tracked in Git.
- **Testing requirements:** Upload and download round trip, type, size, unsafe file names, authorization.

### INC-19 — Pet photos

- **Status:** completed
- **Goal:** Show photos on the pet card.
- **Requirements covered:** §5.1 pet card photos; §3 Pet photo.
- **Scope and outputs:** Pet photo upload and display, reusing INC-18 file handling.
- **Dependencies:** Increments: INC-05, INC-18. Blocking questions: OQ-26, OQ-27.
- **Implementation steps:**
  1. Add the pet photo reference with the OQ-27 cardinality.
  2. Add upload and authorised retrieval, images only.
  3. Display on the pet card.
- **Completion criteria:** Photos can be added and shown according to OQ-27; non-images are rejected; access is authorised.
- **Testing requirements:** Upload, display, validation and authorization tests.

### INC-20 — Vaccinations

- **Status:** completed
- **Goal:** Show a pet's vaccinations on its card.
- **Requirements covered:** §5.1 pet card vaccinations.
- **Scope and outputs:** Depends on OQ-7: either a vaccination record with API and UI, or a view derived from vaccination services.
- **Dependencies:** Increments: INC-11, INC-12. Blocking questions: OQ-7.
- **Implementation steps:**
  1. Apply the OQ-7 decision and update this increment (including how a vaccination service is identified, if derived).
  2. Add the schema or query and its endpoint.
  3. Display vaccinations on the pet card.
- **Completion criteria:** The pet card lists that pet's vaccinations with dates, matching the source chosen in OQ-7.
- **Testing requirements:** Correct pet and date, empty state, soft-deleted pet history, authorization; for derived data, cancelled appointments handled as decided.

### INC-21 — Appointment list shows only results for the selected filters (BUG-008)

- **Status:** completed
- **Goal:** The appointment table never shows rows from an earlier filter while the selected filters are loading or after their request fails.
- **Requirements covered:** §5.2 table of appointments with filters. Source of the defect and expected behaviour: BUG-008 in `context/qa/BUGS.md`.
- **Scope and outputs:** Frontend only: the appointment list (`frontend/src/AppointmentList.tsx`) and, if needed, `frontend/src/useLoaded.ts`; regression tests; the BUG-008 entry and summary row in `context/qa/BUGS.md`. Not included: backend or API changes, changes in behaviour of other screens that use `useLoaded`, a retry button, debouncing, caching, request cancellation or restyling.
- **Dependencies:** Increments: INC-08. Blocking questions: none.
- **Implementation steps:**
  1. Write the regression tests and confirm that the loading and failure tests fail without the fix.
  2. Tie what the list displays to the request for the currently selected filters.
  3. Record the result in `context/qa/BUGS.md`.
- **Completion criteria:**
  - While the request for the selected filters is unanswered, including the first load, a visible loading indication is shown, with no appointment rows and no "No appointments." message.
  - If that request is refused or fails, the error is shown, with no appointment rows, no "No appointments." message and no loading indication.
  - When it succeeds, only its rows are shown, or "No appointments." if there are none, and no earlier error or loading indication remains.
  - An earlier request that answers late does not replace the result of a later one.
  - A session that has ended still returns the user to sign-in.
  - Other screens that use `useLoaded` behave as before.
- **Testing requirements:** Vitest tests of the appointment list for a delayed filter request, a failed filter request, success after a failure, and out-of-order responses. Existing tests are not weakened. `npm test`, `npm run lint` and `npm run build` pass.
- **Browser verification (after the run, not part of the orchestrator's gates):** In the QA environment, repeat BUG-008: as an administrator, delay and then abort the filtered `GET /api/appointments` while changing **Status**, and save one screenshot of each. BUG-008 is marked Verified only after this passes.

### 6.1 Requirement coverage

| `TASK.md` requirement | Increments |
|---|---|
| §2 Administrator duties | INC-02, 04, 05, 08, 16, 17 |
| §2 Veterinarian duties | INC-02, 08, 10, 12, 13 |
| §2 Pet Owner linked to pets and appointments | INC-05, 08, 11 (no owner login, OQ-6) |
| §4 Lifecycle and transition rules | INC-09, 15, 17 |
| §5.1 Owners and pets | INC-04, 05, 11, 19, 20 |
| §5.2 Appointments | INC-08, 09, 10, 12, 13, 15, 18, 21 |
| §5.3 Catalogs and staff | INC-03, 07 |
| §5.4 Totals and payments | INC-12, 14 |
| §5.5 Search | INC-06 |
| §5.6 Authentication and authorization | INC-02 and every later increment |
| §5.7 Audit log | INC-09, 12, 14, 15, 17 |
| §6 Frontend, REST, database, indexes | INC-01, 04, 05; CRUD per entity in INC-03, 04, 05, 07, 08, 12, 13, 14 |
| §6 Technology decisions (C#, ASP.NET Core Web API, .NET, SQL Server, SSMS, EF Core preferred) | Set up in INC-01; applied in every later increment |
| §6 Architecture (Repository Pattern, interfaces, dependency injection) | INC-03A; applied in every later increment |

### 6.2 Deferred or blocked items

| Item | State | Unblocked by |
|---|---|---|
| Pet owner login and owner-facing screens | Not planned (OQ-6 decided: no) | A new user decision |
| Delete of appointments and payments; editing payments (§6 CRUD) | Not built: approved exception (§3.5, `TASK.md` §5) | A new user decision |
| Working hours and double-booking checks | Not planned | OQ-10 |
| Medication stock | Not planned | OQ-11 |
| Stored invoice documents | Not planned | OQ-9 |
| Refunds and overpayment handling | Not planned | OQ-4 |
| Audit log viewing | Not planned | OQ-28 |
| Employees changing their own password, or being required to after a reset | Not planned | A new user decision |
| HTTPS and persistent ASP.NET Core Data Protection keys | Deployment is not planned | A deployment decision |

## 7. Project-level completion criteria

1. Every increment is `completed` with recorded evidence, or deferred by an explicit user decision.
2. Every requirement in `TASK.md` §2 to §6 is met, or recorded as deferred by the user.
3. The lifecycle works end to end, and every transition not in the approved graph is rejected by the backend.
4. Each protected endpoint has allow and deny authorization tests.
5. Totals and balances are calculated only by the backend; status and amount changes are audited.
6. Soft deletion of owners and pets leaves appointment and medical history intact.
7. From a clean checkout, the documented commands build, migrate, test and run the application; all tests pass.
8. No secrets are committed.
9. Documentation matches implemented behaviour.

## 8. Changelog

| Date | Change |
|---|---|
| 2026-12-28 | Initial proposed plan: 20 increments, open questions OQ-1 to OQ-30, assumptions A-1 to A-7. |
| 2026-12-30 | Documentation correction: OQ-17 and §6.2 now record the approved decision that appointments and payments are never deleted. No increment or behaviour changed. |
| 2026-12-30 | Proposed INC-21 to fix BUG-008 (stale appointment rows while a filter loads or fails), status `pending`, awaiting the user's approval. No other increment changed. |
| 2026-12-28 | The user defined the employee "rate" as a rating from 1 to 5 (OQ-12); renamed to `rating` and verified. Earlier entries keep the old wording. |
| 2026-12-28 | Final review approved: §3.5 decisions recorded and implemented, review findings fixed, tests added. |
| 2026-12-28 | The user approved continuing from INC-06 to INC-20 with sensible defaults (§3.4). All implemented and verified; status `completed`. |
| 2026-12-28 | Implemented and verified INC-05; status `completed`. |
| 2026-12-28 | Recorded the user's decisions for INC-02: cookie sessions (OQ-13), no owner login (OQ-6), one account per employee and first administrator seeded from secrets (OQ-22). Updated INC-02. §2 predates INC-01; `context/PROGRESS.md` describes the current state. |
| 2026-12-28 | Before implementing INC-03, recorded the user's decisions: rate is a stored number without calculations (OQ-12 deferred), and account creation, role assignment, password reset and activation belong to INC-03. These close the gap that no increment created further accounts or reset passwords. Added A-9 to A-12, rewrote INC-03 (including the administrator-lockout safeguards), and added the account requirements to `TASK.md` §5.3. No other increment changed. |
| 2026-12-28 | Recorded the user's decisions on weight history (OQ-8), pet archiving (OQ-31) and history after transfer (OQ-19) in `TASK.md` §5.1. Added OQ-33 and A-16 to A-20; updated INC-05, 08, 10 and 11, including veterinarian access and visit-linked weights, which wait for appointments. |
| 2026-12-28 | At the user's suggestion, a lock conflict now answers 409 instead of 500 (INC-03). Implemented and verified INC-04; status `completed`. |
| 2026-12-28 | Recorded the user's owner archival decisions (OQ-18 for owners; transfer part of OQ-19) in `TASK.md` §5.1. Added OQ-31 (archiving pets), OQ-32 (what "open" means) and A-13 to A-15; updated INC-04, 05, 06, 08, 11 and 13; listed deferred authentication work in §6.2. |
| 2026-12-28 | Fixed an INC-03 defect before INC-04: the administrator lock's result was not checked. Added the refused-lock criterion and test requirement to INC-03 and verified them; statuses unchanged. |
| 2026-12-28 | The user approved INC-03A, with database-specific locking kept inside Infrastructure (§4.5). Implemented and verified; status `completed`. |
| 2026-12-28 | Recorded the user's decision that the Repository Pattern with interfaces and dependency injection is mandatory (new §4.5, `TASK.md` §6). Added INC-03A to move the code of INC-01 to INC-03, made INC-04 depend on it, added R-12 and noted the convention in the §6 introduction. Completed increments keep their status. |
| 2026-12-28 | Re-scoping after INC-01 was stopped before implementation on blocking questions. Cause: OQ-13 still listed backend and database, which `TASK.md` §6 decides, and OQ-30 and the project structure were undecided. Changes: recorded the user's decisions on structure, frontend, .NET 10 and Git root (new §4.4) and the `TASK.md` §6 technology (§4.1); resolved OQ-30; narrowed OQ-13 to JWT or sessions, no longer blocking INC-01; added A-8 and R-11; closed R-1 and updated R-2; rewrote INC-01's scope, dependencies, steps, completion criteria and testing requirements (the clean-checkout check no longer presumes a commit); updated §2, §6 introduction, INC-02 dependencies wording and §6.1. Removed the outdated discrepancy about the balance rule, which the current root `CLAUDE.md` does not contain. No increment status changed. |
