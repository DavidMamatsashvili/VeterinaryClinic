# Task 3 — Agents, MCP and QA

Tracks the AI SDLC Task 3 assignment. It is not a product increment; `context/PLAN.md` is unaffected.

**Status (2026-12-30): not complete.** The Stage 2 checkpoint passed. BUG-008 was since fixed and verified (INC-21). BUG-001 is not fixed, no refactoring has been applied, and the final verification has not been run.

## Requirements

| ID | Requirement |
|---|---|
| R1 | Specialized refactor, test and QA agents with clear responsibilities, tools and outputs. |
| R2 | A useful MCP server, connected, verified and documented. |
| R3 | Run the agents: inspect the application, identify issues, make focused improvements, using MCP tools. |
| R4 | QA tests the main user flows and documents reproducible bugs; an implementation agent fixes them with regression tests. |
| R5 | Run automated tests, repeat affected QA scenarios, review the agents' changes and evidence. |

## Requirement status

| ID | Status | Done, with evidence | Remaining |
|---|---|---|---|
| R1 | Done | `qa`, `test` and `refactor` agents and the adapted `implementation` agent in `.claude/agents/`, listed with tools and limits in its `README.md` | — |
| R2 | Done | Playwright MCP, below; `.mcp.json`; `README.md`, "Browser QA with Playwright MCP" | — |
| R3 | Partly | `qa`, `test` and `implementation` ran and produced results | `refactor` has only analyzed; it has made no improvement |
| R4 | Partly | W01–W13 run; 8 bugs documented; BUG-002 to BUG-008 verified, each with regression tests (`context/qa/`) | BUG-001 |
| R5 | Partly | Stage 2 checkpoint: build, 408 backend, 88 frontend, lint, format, 13 of 13 end to end; affected scenarios repeated for BUG-002 to BUG-007 | Repeat after the remaining changes; full browser pass, mobile width, user review |

## Agents and their contributions

| Agent | Definition | Contribution |
|---|---|---|
| `qa` | `.claude/agents/qa.md` | Used Playwright MCP in the first round. After the fixes, verified BUG-002 to BUG-007 in the browser (the first BUG-007 run was interrupted and repeated at the checkpoint). |
| `test` | `.claude/agents/test.md` | Analyzed coverage gaps. Then added 56 test cases for T-01 to T-07 in `backend/tests/VeterinaryClinic.Api.Tests/RequirementRegressionTests.cs`; it reported no suspected bugs. |
| `implementation` | `.claude/agents/implementation.md` | Fixed BUG-002 to BUG-007, one per run, each with regression tests that failed before the fix. |
| `refactor` | `.claude/agents/refactor.md` | Analyzed candidates only. **No code change.** |

- The write-mode QA run (W01–W13) was done by the main session, not the `qa` agent.
- The earlier `test` and `refactor` analysis reports were not saved to a file in the repository.

## Playwright MCP

- Configuration: `.mcp.json` starts `@playwright/mcp@0.0.88` with `--isolated` and `--secrets .qa/secrets.env`. `.claude/settings.json` denies reading or editing that file.
- Connection verified: see "Setup evidence" below.
- Used for: the read-only run, the write-mode run and the fix verifications, against `http://localhost:5183` only.
- Environment: `frontend/e2e/qa-env.mjs` (`npm run qa:init`, `qa:start`, `qa:stop`), with its own ports and a database that is dropped on stop.

## Bugs

Details are in `context/qa/BUGS.md`.

| Bug | Summary | State |
|---|---|---|
| BUG-001 | Unknown address is blank | Confirmed, not started |
| BUG-002 | Repeated clicks create duplicates | Verified |
| BUG-003 | Catalog toggle clears the form | Verified |
| BUG-004 | A deactivated medication's prescription cannot be edited | Verified |
| BUG-005 | Doctor form on finished appointments | Verified |
| BUG-006 | Inactive doctor shows as "Not assigned" | Verified |
| BUG-007 | An edit overlapping archiving changes the archived pet | Verified |
| BUG-008 | Stale rows while a filter loads or fails | Verified (INC-21) |

## Test results

The full table with sources is in `context/qa/QA_REPORT.md`, "Automated test results".

| Suite | Baseline | Latest | Source of latest |
|---|---|---|---|
| Backend | 350 | 408 (56 requirement cases, 2 for BUG-007) | Stage 2 checkpoint, main session |
| Frontend | 67 | 88 (3, 6, 2, 6 and 4 for BUG-002 to BUG-006) | Stage 2 checkpoint, main session |
| End to end | 13 of 13 | 13 of 13 | Stage 2 checkpoint, main session |

## Interrupted and unfinished

- **Refactoring:** not started. The user requires at least one behaviour-preserving refactoring by the `refactor` agent, with the same tests run before and after.
- **Final verification:** to be run after BUG-001 and the refactoring. The Stage 2 checkpoint covers the state before them.
- **Open decision:** whether a veterinarian should still open their own cancelled visit. Current behaviour is kept (`QA_REPORT.md`).

## Safeguards (user, 2026-12-29)

- Baseline copy in `..\VeterinaryClinic-baseline` is read-only and holds no secrets or generated files.
- QA uses its own database and ports. Cleanup drops only the exact database the QA environment created, never by name prefix.
- Synthetic data and disposable accounts only. Verify isolation before any write.
- QA starts read-only. Creating test records needs the user's approval.
- No functional bug fix or refactoring until the user approves it; then one issue at a time. On 2026-12-29 the user approved BUG-002 to BUG-008, a decision on BUG-001, tests T-01 to T-07 and one low-risk refactoring.
- Keep the xUnit, Vitest and `lifecycle.mjs` infrastructure. No `@playwright/test` without a concrete need.
- Nothing is staged, committed or pushed. (Replaced on 2026-12-29: the user put the project on GitHub; see `context/PROGRESS.md`.)

## Changes

### Setup

| # | File | Purpose | Req | Verification |
|---|---|---|---|---|
| 1 | `context/TASK3.md` | Requirements, plan and status | R5 | Each requirement has a status and evidence |
| 2 | `.gitignore` | Ignore `.playwright-mcp/`, `.qa/` | R2 | `git check-ignore -v` |
| 3 | `.mcp.json` | Pin 0.0.88, `--isolated`, `--secrets` | R2 | Connects; secret typed by name and masked |
| 4 | `.claude/settings.json` | Deny reading the secrets file | R2 | Read attempt refused |
| 5 | `frontend/e2e/qa-env.mjs` | Isolated QA environment | R4 | Starts, isolated, stops, drops its own database only |
| 6 | `frontend/package.json` | `qa:init`, `qa:start`, `qa:stop` scripts | R4 | Each runs |
| 7 | `frontend/e2e/lifecycle.mjs` | Fail early on busy ports | R5 | Refuses when busy; 13 of 13 when free |
| 8 | `.claude/agents/qa.md` | QA agent | R1, R2, R4 | Reaches Playwright MCP |
| 9 | `.claude/agents/test.md` | Test agent | R1, R3 | Added tests pass and were shown able to fail |
| 10 | `.claude/agents/refactor.md` | Refactor agent | R1, R3 | **Not yet verified:** no change applied |
| 11 | `.claude/agents/implementation.md` | One-bug fix mode | R1, R4 | Fixed bugs by ID |
| 12 | `.claude/skills/qa-flows/SKILL.md` | QA scenarios and bug format | R3, R4 | Every flow has steps and expected results |
| 13 | `context/qa/BUGS.md`, `context/qa/QA_REPORT.md`, `context/qa/evidence/` | Bugs, results, evidence | R4, R5 | Results link to evidence |
| 14 | `.claude/rules/testing.md` | Cover `e2e/`; regression rules | R4 | Path patterns match `e2e` files |
| 15 | `.claude/agents/README.md`, `.claude/skills/README.md`, `.claude/rules/README.md` | List artifacts | R1 | Match directory contents |
| 16 | `README.md`, `CLAUDE.md` | MCP setup, QA environment, commands | R2 | Documented commands run |
| 17 | `context/PROGRESS.md` | Outcomes and test counts | R5 | Matches the latest recorded runs |

### Application code and tests (after approval)

| Purpose | Files |
|---|---|
| BUG-002 | `frontend/src/useSingleSubmit.ts` (new), `BookAppointment.tsx`, `ItemsSection.tsx`, `Appointments.test.tsx` |
| BUG-003 | `frontend/src/CatalogPage.tsx`, `Screens.test.tsx` |
| BUG-004 | `frontend/src/ItemsSection.tsx`, `Appointments.test.tsx` |
| BUG-005 | `frontend/src/AppointmentPage.tsx`, `Appointments.test.tsx` |
| BUG-006 | `frontend/src/DoctorSelect.tsx`, `BookingSection.tsx`, `Appointments.test.tsx` |
| BUG-007 | `backend/src/VeterinaryClinic.Api/Application/Services/PetService.cs`, `backend/tests/VeterinaryClinic.Api.Tests/ConcurrencyTests.cs` |
| T-01 to T-07 | `backend/tests/VeterinaryClinic.Api.Tests/RequirementRegressionTests.cs` (new) |

No migration, dependency or new test framework.

## Steps

| Step | Status |
|---|---|
| 1. Baseline copy and existing tests | done |
| 2. MCP and QA environment (changes 1–7) | done |
| 3. Agents and skill (changes 8–17) | done |
| 4. QA run and agent findings (read-only first) | done: read-only run, `test` and `refactor` analyses, write-mode run W01–W13 |
| 5. User approves bugs, fixes, refactoring and tests | done (2026-12-29) |
| 6. Fix and improve, one at a time | partly: tests and BUG-002 to BUG-008 done; BUG-001 and refactoring not started |
| 7. Verify | partly: per-bug checks and the Stage 2 checkpoint; no final verification |
| 8. User review; final documentation | pending |

## Baseline (2026-12-29, before any Task 3 change)

Copy: 259 files, all read-only; no dependencies, build output, uploads, local settings or secrets.

| Check | Result |
|---|---|
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test` | 350 passed, 0 failed |
| `dotnet format --verify-no-changes` | passed |
| `npm test` | 67 passed, 7 files |
| `npm run lint`, `npm run build` | passed |
| `npm run e2e` | 13 of 13; its database dropped |

Development database before QA setup: 2 employees, 2 owners, 3 appointments.

## Setup evidence (2026-12-29)

As recorded at setup time. The last `qa` agent row was resolved by restarting Claude Code.

| Check | Result |
|---|---|
| 0.0.88 options | `--isolated` and `--secrets` are in its help and source; a missing secrets file stops the server |
| `claude mcp list` with the new `.mcp.json` | Connected |
| Fresh 0.0.88 server with those options | 25 tools; signed in to 5183 by key name; response and request body masked; no generated password in responses or `.playwright-mcp/`. A first attempt did not sign in, probably because it checked before the first page load finished |
| Reading `.qa/secrets.env` | Refused by the deny rule |
| `git check-ignore` | `.qa/` and `.playwright-mcp/` ignored |
| `qa:start` | Reported the QA database name before migrating |
| `qa:stop` with a decoy `VeterinaryClinic_QA_…` database | Only its own database dropped; decoy kept (removed afterwards by hand) |
| `qa:stop` after a forced kill | Leftover database dropped. The busy-port refusal was not exercised |
| Development database afterwards | 2/2/3, unchanged |
| `lifecycle.mjs` with 5080 busy | Refused, exit 1 |
| `npm run e2e`, `npm test`, `npm run lint` | 13 of 13; 67 passed; passed |
| `qa-flows` skill | Registered |
| `qa` agent in the running session | **Not found**: Claude Code must be restarted |
| Baseline comparison | 12 files modified, 10 added (one is the ignored secrets file); nothing under `backend/` or `frontend/src/`; nothing staged |

## Kept outside the repository

`%LOCALAPPDATA%\Temp\vc-task3` holds a source snapshot taken before the fixes and the development database fingerprint from that time. Nothing is committed, so the snapshot (or the baseline copy) is how the changes can be compared.
