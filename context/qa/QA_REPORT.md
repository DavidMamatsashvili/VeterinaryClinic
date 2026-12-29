# QA Report

Scenarios are in `.claude/skills/qa-flows/SKILL.md`. Bugs are in `context/qa/BUGS.md`.

## Run 2026-12-29 — read-only

- Environment: `http://localhost:5183`, fresh browser, database with no owners, pets, appointments, services or medications; one employee (`qa.admin`).
- Account: `qa.admin`. No records were created, changed or deleted.
- Result: 1 bug (BUG-001, S4).

### Results

| ID | Result | Tested | Not run |
|---|---|---|---|
| R01 | Pass | Empty sign-in keeps the form; no request sent. | |
| R02 | Pass | `qa.nobody`, once: "Invalid user name or password." | Comparison with a wrong password on a real account (not allowed). |
| R03 | Pass | `/#/owners`, `/#/employees`, `/#/appointments` signed out show only the sign-in form; no data requests. | |
| R04 | Pass | Home, Appointments, Search, Owners, Services, Medications, Employees load; API calls 200; no console errors after sign-in (see observation 1). | |
| R05 | Pass for what was reachable | New owner and new employee submitted empty: focus moves to the first required field, no request sent. Book appointment: empty pet lookup blocked the same way. | Booking form itself (needs synthetic data: a pet). Server-side field error messages. The browser's validation popup is not visible in the screenshots. |
| R06 | Pass | No-match search shows "Nothing found." | No match among existing records (needs synthetic data). |
| R07 | Pass for what was reachable | Status, date and pet name filters sent correctly, answered 200, "No appointments." | Whether filters select the right rows; doctor filter (only "Any"; needs synthetic data). |
| R08 | **Fail** | Missing owner, pet, appointment and employee IDs (999999) show a "not found" message. `/#/nonsense` is blank: BUG-001. | |
| R09 | Pass | Full page load keeps the session; back returns to the right screen. | F5 key press did not reload in this browser; the reload was done by leaving the site and going back. |
| R10 | Pass | At 375 px: the seven navigation screens and the new employee form. Wide tables scroll horizontally inside their container. | Record detail screens and tables with rows (need synthetic data). |
| R11 | Pass | After sign-out, going back through three earlier screens shows only the sign-in form. | |

Write scenarios W01 to W13: not run (no write approval).

### Observations (not tied to a TASK.md requirement)

1. Services and Medications show only the table header when empty; Owners, Appointments and Search show a message.
2. Missing owner, pet and employee show only "Not Found", while a missing appointment shows "Appointment not found.". The missing-pet and missing-appointment views showed no back link.
3. On page load several requests appear once as aborted and are then repeated successfully (probably the development server's double rendering; not verified).
4. Before this run, during a preflight in another browser session, the sign-in form was pre-filled and changed without any QA tool action, and three sign-in attempts were refused that QA had not made. It did not recur in this run.

### Evidence (`context/qa/evidence/`)

- `R01-empty-sign-in.png`, `R02-unknown-user-refused.png`
- `R04-appointments.png`, `R04-services-empty.png`
- `R05-owner-empty.png`, `R05-employee-empty.png`, `R05-book-appointment-empty.png`
- `R06-no-results.png`, `R07-filters.png`
- `R08-nonsense.png`, `R08-missing-id.png`, `BUG-001-unknown-address-blank.png`
- `R10-375-home.png`, `-appointments.png`, `-appointments-viewport.png`, `-search.png`, `-owners.png`, `-services.png`, `-services-viewport.png`, `-medications.png`, `-employees.png`, `-new-employee.png`
- `R11-back-after-sign-out.png`

## Run 2026-12-29 — write mode (approved by the user)

- Environment: `http://localhost:5183`, database `VeterinaryClinic_QA_fe8374a839074d59b7fd3871788ff181`, created for this run and dropped afterwards.
- Isolation, checked before the first write: the QA API had a session on the QA database only, which held one account (`qa.admin`); nothing listened on 5080 or 5173.
- Development database: per-table row counts and checksums identical before and after.
- Data: synthetic only (`QA ` names, `555` phones, `qa.vet`, `qa.vet2`, `qa.lock`).
- Method: the UI through Playwright MCP, plus in-page API calls for server checks and some setup, request delays or aborts (BUG-002, BUG-008), and temporary row locks on the QA database (BUG-007). Run by the main session, not the `qa` agent. No application code or tests changed; automated tests were not run.

### Scenarios

| ID | Result | Tested | Not run |
|---|---|---|---|
| W01 | Pass | Create `qa.vet`; reset (old password refused); deactivate (session ended, sign-in refused); reactivate. | |
| W02 | Pass; BUG-003 | Services (one vaccination) and medications; duplicate code and SKU 409; negative price blocked by the form and 400 from the API. | Duplicate code through an edit. |
| W03 | Pass; BUG-007 | Owners and pets created, edited, archived, restored; two weights; photo. | |
| W04 | Pass | Archive and transfer refused with open visits; after transfer the pet keeps 11 visits and the vaccination; the previous owner keeps their timeline. | |
| W05 | Pass | Full and partial name, phone, pet name, chip; no match. | |
| W06 | Pass; BUG-002, BUG-006 | Booking; overlap refused; adjacent slot accepted. | |
| W07 | Pass | Booking to Closed with OnHold and Resume; only the role's actions offered. | |
| W08 | Pass for what was run; BUG-005 | Cancel without reason blocked (API 400); cancel from Booking and CheckIn; Paid rolled back to Ready; six changes to a Closed visit refused (409); correction note. | Cancelling a mistaken InProgress or OnHold visit; rollback from other states. |
| W09 | Pass; BUG-004 | Clinical record, weight, items, prescriptions, image attachment; vaccination in pet history. | PDF attachment. |
| W10 | Pass | Navigation, list, visit, pet card, catalog addresses, API bodies: no money values; own visits only in the list. | |
| W11 | Pass | Early and partial "paid" refused; overpayment refused; partial payment, reversal, full payment; invoice matches. | |
| W12 | Pass | 13 administrator addresses and the administrator API calls tried: refused (403). | |
| W13 | Pass | Five wrong passwords for `qa.lock`; the correct one is then refused with the same message. | Unlock after 15 minutes or by password reset. |

### Suspected issues

| Suspicion | Verdict |
|---|---|
| Assigning doctors to terminal appointments | Confirmed in the UI (BUG-005). The server refuses, so no data changes. |
| Editing prescriptions of deactivated medications | Confirmed (BUG-004). UI only; the API accepts. |
| Duplicate submission from repeated clicks | Confirmed (BUG-002). |
| Catalog activation or deactivation while editing | Confirmed (BUG-003). |
| Concurrent pet editing and archiving | Confirmed with forced timing (BUG-007). |
| Stale results after filter changes | Partly confirmed (BUG-008): old rows stay while loading or after failure. Disproved for out-of-order responses. |
| Inactive doctor already assigned | Confirmed (BUG-006). |

### Veterinarian access to own cancelled appointments

`TASK.md` wording, in the "Decisions after the final review" list under §5.7 (§5.4 is "Totals and payments" and says nothing about access): "A veterinarian sees a pet and its full medical history only through an appointment assigned to them that is not cancelled." §2 says the veterinarian "Sees assigned appointments".

Tested with a pet whose only appointment with the veterinarian was cancelled from CheckIn after a diagnosis and prescription were recorded:

- Refused (403): pet card, history, vaccinations, weights, photos.
- Allowed: the cancelled appointment stays in the list and opens, with its own complaint, anamnesis, diagnosis and prescription, pet name and owner name. Writing to it returns 409.

**Verdict: compliant with the literal wording**, which limits access to the pet and its full history and does not hide the assigned appointment. A stricter reading is possible, because that visit's records are part of the pet's history. This needs a product decision; it is not logged as a bug. Evidence: `VET-cancelled-visit-readable.png`, `VET-cancelled-pet-card-refused.png`.

### Observations (not logged as bugs)

1. A visit dated in a later year could be checked in and treated on 2026-12-29. `TASK.md` does not forbid it.
2. Old error messages stay until the next submission of the same form, so two can show together.
3. From the code, not tried: the doctor filter lists active veterinarians only, so a deactivated doctor's visits cannot be filtered by doctor.

Evidence for passing scenarios is in `context/qa/evidence/`, named by scenario.

The W01–W13 results above describe the application **before** the fixes below. The full set has not been repeated since.

## Run 2026-12-29 — fix verification

Only the scenario affected by each fix was repeated, in a fresh isolated QA environment. The `qa` agent drove the browser through Playwright MCP and reported to the main session. Screenshots are `context/qa/evidence/FIX-BUG-*.png`; they have not been reviewed, except those of BUG-007 (see below).

| Bug | Scenario | Run by | Result |
|---|---|---|---|
| BUG-002 | W06, W09: double click, double Enter, deliberate second submission | `qa` agent | Pass |
| BUG-002 | Repeat click and form submit during a 3 s delayed response | Main session | Pass |
| BUG-003 | W02: activate and deactivate while editing or typing, on Services and Medications | `qa` agent | Pass |
| BUG-004 | W09: edit a prescription of a deactivated medication | `qa` agent | Pass |
| BUG-005 | W08: doctor form by status with a deactivated doctor | `qa` agent | Pass |
| BUG-006 | W06: display, refused save and reassignment | `qa` agent | Pass |
| BUG-007 | W03 and the pet part of W04 | `qa` agent | Interrupted, no result; completed in the checkpoint below |
| BUG-007 | Lock-timed race against the fixed build | — | Not run then; passed in the checkpoint below |
| BUG-008 | — | — | Not fixed, not repeated |
| BUG-001 | — | — | Not fixed, not repeated |

**Interrupted BUG-007 run.** The agent was stopped at the user's request before it reported. Screenshots `FIX-BUG-007-01` to `09` exist and are kept, but are not a pass. The agent's last message said the photo upload and the refusal to archive a pet with an open visit were still to run. The environment was then stopped with `npm run qa:stop`; only the `VeterinaryClinic` database remained and ports 5090 and 5183 were free.

**Development database.** Compared after the write-mode run and again in the checkpoint below.

**Not run since the fixes:** mobile width, the role-restriction scenarios (W10, W12) and the rest of W01–W13.

## Automated test results (2026-12-29)

| Check | Result | When | Source |
|---|---|---|---|
| Backend tests | 350 passed | Before the fixes | Main session |
| Frontend tests | 67 passed | Before the fixes | Main session |
| Backend tests | 406 passed | After the new requirement tests | `test` agent; rerun by the main session |
| `dotnet build` | 0 warnings, 0 errors | Stage 2 checkpoint | Main session |
| Backend tests | 408 passed, 0 failed, 0 skipped | Stage 2 checkpoint | Main session |
| Backend format check | Passed | Stage 2 checkpoint | Main session |
| Frontend tests | 88 passed, 7 files | Stage 2 checkpoint | Main session |
| Frontend lint | Passed | Stage 2 checkpoint | Main session |
| Frontend production build | Passed | Stage 2 checkpoint | Main session |
| End to end (`npm run e2e`) | 13 of 13; its database dropped | Stage 2 checkpoint | Main session |

## Run 2026-12-29 — Stage 2 checkpoint (BUG-007)

Fresh isolated QA environment, checked before the first write: the API had a session on the QA database only, and nothing listened on 5080 or 5173. Synthetic data only. No application code or test changed (source checksums identical before and after).

| Step | Run by | Result |
|---|---|---|
| Edit and save a pet; two weights | `qa` agent | Pass |
| Archive (read-only, no weight form); restore; edit and weigh again | `qa` agent | Pass |
| Transfer a pet; archive and restore an owner | `qa` agent | Pass |
| Stale second tab: save and add weight after archiving | `qa` agent | Pass: both 409, nothing stored |
| Photo upload, shown after reload | `qa` agent | Pass |
| Archive a pet, and its owner, with an open visit | `qa` agent | Pass: both refused (409) |
| Lock-timed race: archive pending, then edit and weight | Main session | Pass, 2 of 2 rounds |

- Race: the archive's `UPDATE` waited on a row lock held by the test; the edit and the weighing waited on the application lock behind it. Both then answered 409 "An archived pet cannot be changed", and the coloring and weights were unchanged. Before the fix the same edit returned 200.
- The stale-tab step is sequential and does not exercise the lock; the race does.
- Observation, not logged: after the refusal the stale tab still shows the pet as active, with the typed values, until reloaded.
- Screenshots: `STAGE2-BUG-007-*.png`. The `qa` agent opened its 13 and reported that each shows what it claims; the main session opened the stale-reload and race images.
- Earlier screenshots `FIX-BUG-007-01` to `09`, from the interrupted run: opened by the main session. All nine are readable and match their names (edit and weights, archived read-only, restored, transferred, owner archived and restored, stale save and weight refused, stored values unchanged). They are **supporting evidence only**, as that run never reported a result.
- Cleanup: the QA environment was stopped; only `VeterinaryClinic` remained and ports 5080, 5173, 5090 and 5183 were free.
- Development database: per-table row counts and checksums identical to the fingerprint saved before the fix round.

Still not repeated since the fixes: mobile width, W10 and W12 in the browser, and the other W scenarios not affected by a fix. End to end covers the main flow and "veterinarian sees no money".
