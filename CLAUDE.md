# Project Instructions

## Project Overview

A web application for running a veterinary clinic: owners, pets, appointments, prescriptions, medications and payments. It keeps a full medical history per pet and a transparent appointment lifecycle. A goal of the project is also to learn the AI SDLC.

## Technology Stack

`TASK.md` §6 is the source of truth. The frontend and authentication choices are later user decisions, recorded in `context/PLAN.md` §4.4 and OQ-13.

| Area | Choice | Status |
|---|---|---|
| Backend | C#, ASP.NET Core Web API, .NET | Mandatory |
| Database | Microsoft SQL Server, administered with SSMS | Mandatory |
| Data access | Entity Framework Core | Preferred |
| Frontend | React, TypeScript, Vite, in `frontend/` | Decided |
| Authentication | Cookie sessions: HttpOnly session cookie, server-side sessions, CSRF token (`README.md`, "Sign-in") | Decided, implemented |

## Before Implementing

1. Read `TASK.md` for what the application must do.
2. Read `context/PLAN.md` for the increment being worked on, its dependencies and its open questions, and `context/PROGRESS.md` for what is already done.
3. Read the rules in `.claude/rules/` that apply to the files involved. Path-scoped rules load when a matching file is read, so open the relevant rule yourself before creating a new file.

If `PLAN.md` and `TASK.md` disagree, `TASK.md` wins; report the conflict.

## Scope

- Do not introduce functionality that is not in `TASK.md`. If something seems missing, propose it and wait for a decision.
- Do not silently expand an increment.
- Do not resolve an open question by choosing an answer in code. Ask when it materially affects the work; otherwise record a conservative assumption.
- Appointment lifecycle states, transitions and rules are defined only in `TASK.md` §4. Do not restate or reinterpret them; if a transition is unclear, record the question.

## Coding Conventions

- Follow the naming, formatting and patterns already in the repository, and standard C# and .NET conventions.
- Prefer simple, maintainable solutions over unnecessary abstractions.
- Make the smallest change that correctly solves the task.
- Do not invent files, APIs, dependencies or commands. Verify them.

## Architecture Principles

- Keep presentation, application, domain and infrastructure responsibilities separated.
- The backend must use the Repository Pattern with interfaces and dependency injection: controllers depend on service interfaces, services on repository interfaces, and only Infrastructure accesses the database. Folder and persistence rules are in `.claude/rules/backend.md`.
- Keep business rules out of controllers and UI components.
- Keep appointment lifecycle decisions in one explicit state-transition service.
- Enforce authorization, validation and state transitions on the backend; frontend checks are no substitute.
- Calculate totals and balances on the backend.
- Preserve appointment and medical history, including when owners or pets are soft-deleted.
- Keep an audit trail of status changes, rollbacks and amount changes.
- One owner may have many pets; each pet has one owner.

## Build and Test Commands

Backend, from `backend/`:

| Task | Command |
|---|---|
| Restore local tools (`dotnet-ef`) | `dotnet tool restore` |
| Build | `dotnet build VeterinaryClinic.slnx` |
| Test (needs SQL Server) | `dotnet test VeterinaryClinic.slnx` |
| Check formatting | `dotnet format VeterinaryClinic.slnx --verify-no-changes` |
| Apply migrations | `dotnet ef database update --project src/VeterinaryClinic.Api` |
| Add a migration | `dotnet ef migrations add <Name> --project src/VeterinaryClinic.Api --output-dir Infrastructure/Persistence/Migrations` |
| Run | `dotnet run --project src/VeterinaryClinic.Api` (http://localhost:5080) |

Frontend, from `frontend/`:

| Task | Command |
|---|---|
| Install | `npm ci` |
| Build | `npm run build` |
| Test | `npm test` |
| Lint | `npm run lint` |
| Run | `npm run dev` (http://localhost:5173) |
| End to end (needs SQL Server and Edge) | `npm run e2e` |
| Browser QA environment | `npm run qa:init` once, then `npm run qa:start` / `npm run qa:stop` (http://localhost:5183) |

Setup and configuration details are in `README.md`.

## Orchestrator

`/run-orchestrator` runs pending increments; the workflow is in `.claude/agents/README.md` and the hooks in `.claude/hooks/README.md`. Check its scripts with `node --test .claude/scripts/orchestrator.test.mjs`.

`master` is the baseline. Orchestrated work happens on a `feature/` branch with one commit per increment. Never push or open a pull request without the user's approval.

## Development Practices

- Add or update tests for changed behavior, especially business rules and authorization.
- Run the relevant formatter, build and tests when tooling is available.
- Do not claim a build or test passed unless it was run and its result checked. Explain anything that could not be run.
- Review changes for regressions and unintended scope.
- Never commit passwords, tokens, keys, connection strings with credentials or other secrets.
- Follow least privilege. Do not log passwords, tokens or unnecessary personal data.
- Before staging or committing, confirm the Git repository root is this project folder. Never stage files outside it.

## Documentation

- `TASK.md`: what the application should do.
- `context/PLAN.md`: the ordered implementation approach.
- `context/PROGRESS.md`: actual progress and verified outcomes.
- `context/TASK3.md` and `context/qa/`: the agents, MCP and QA assignment, its bugs and evidence.
- Update documentation when a decision or implemented behavior changes.
