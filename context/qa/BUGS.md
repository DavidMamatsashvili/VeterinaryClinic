# QA Bugs

Format, severity and statuses are in `.claude/skills/qa-flows/SKILL.md`.

## Summary (2026-12-29)

| Bug | Severity | Status | Note |
|---|---|---|---|
| BUG-001 | S4 | Confirmed | Not started |
| BUG-002 | S3 | Verified | Other forms still have no pending guard |
| BUG-003 | S3 | Verified | |
| BUG-004 | S3 | Verified | |
| BUG-005 | S3 | Verified | |
| BUG-006 | S3 | Verified | |
| BUG-007 | S3 | Verified | Related photo upload and owner update not changed |
| BUG-008 | S4 | Verified | |

Sources of results in the entries: the `Results` lines are reported by the `implementation` agent, except where the main session says it reran them (backend 406 and 408). The frontend counts (70 to 88) were not rerun by the main session. The `FIX-BUG-*` screenshots were saved by the `qa` agent; only those of BUG-007 have been reviewed.

## Entries

### BUG-001 — Unknown address leaves the content area blank
- Severity: S4
- Status: Confirmed
- Scenario: R08
- Affected workflow: navigation and error handling (mistyped or outdated address)
- Role and viewport: Administrator (`qa.admin`), default desktop viewport
- Steps:
  1. Sign in as `qa.admin`.
  2. Open `/#/nonsense`.
- Expected (TASK.md §6, as applied by scenario R08): a clear message, not a blank or broken page. `TASK.md` does not mention unknown addresses explicitly; the expectation comes from the R08 scenario.
- Actual: the header and navigation are shown, but the main area is empty, with no message. No console error.
- Reproduced: 2 of 2 (second time on a fresh page load)
- Evidence: `context/qa/evidence/BUG-001-unknown-address-blank.png`, `context/qa/evidence/R08-nonsense.png`
- Resolution: not started. On 2026-12-29 the user asked for a decision on whether to fix it, preferring a simple not-found page or safe redirect; the decision has not been made.

The entries below come from the 2026-12-29 write-mode run. It used synthetic data in the isolated QA environment; the database was dropped afterwards. Evidence paths are under `context/qa/evidence/`.

### BUG-002 — Repeated clicks create duplicate records
- Severity: S3
- Status: Verified
- Scenario: W06, W09
- Role and viewport: Administrator (booking), Veterinarian (items, prescriptions); default desktop
- Steps:
  1. Open a pet's **Book appointment** form, fill it with no doctor, and double-click **Book**.
  2. Or click **Book**, and click again while the response is slow (delayed 3 s in the test).
  3. As the assigned veterinarian in InProgress, double-click **Add item**, or **Prescribe**.
- Expected (TASK.md §5.2; not stated explicitly): one record per intended action.
- Actual: two identical records. The button stays enabled while the request is pending. A duplicated item raises the total. With a doctor assigned, the overlap rule refuses the second booking.
- Reproduced: booking by double click 2 of 2, on a slow response 1 of 1; item 1 of 1; prescription 1 of 1
- Evidence: `BUG-duplicate-booking-list.png`, `BUG-double-click-items-prescriptions.png`; two `POST /api/appointments`, both 200
- Not tested: other forms (weight, correction note, catalog add, upload)
- Cause: the booking, **Add item** and **Prescribe** submit handlers did not track a pending request, so every click or Enter sent another `POST`. The two items-page handlers also called `send` before `run`, so a check inside `run` would have been too late.
- Fix (frontend only): a ref-based guard, `useSingleSubmit`, ignores a submission while the previous one is pending and sends nothing for it; it is released on success and on failure. The button still looks enabled meanwhile. No server-side safeguard was added.
- Files: `frontend/src/useSingleSubmit.ts` (new), `frontend/src/BookAppointment.tsx`, `frontend/src/ItemsSection.tsx`, `frontend/src/Appointments.test.tsx`
- Regression tests (`Appointments.test.tsx`):
  - "books one appointment when Book is submitted again while the request is pending"
  - "adds one item when the form is submitted again while the request is pending"
  - "adds one prescription when the form is submitted again while the request is pending"
- Results (2026-12-29): before the fix all three failed (3 `POST`s sent, 1 expected). After it, `npm test` 70 of 70 passed, `npm run lint` and `npm run build` passed. Backend tests and `npm run e2e` were not run in that fix run.
- Browser verification (2026-12-29): `qa` agent: double-click Book, double Enter, double-click Add item and Prescribe each sent one `POST` and made one record; a deliberate second add and prescribe made a second record. Main session: with a 3 s delayed response, click, click and form submit sent one `POST` each for booking, item and prescription. Evidence: `FIX-BUG-002-*.png`.
- Remaining limit: a second click made after the first request has already finished counts as a new submission. **Add item** keeps its values, so a slow double click on a fast server can still add two items.
- Remaining limit: the API does not deduplicate, so a second tab or a retry can still create duplicates.
- Found by code search, not tested or changed: other forms without a pending guard, among them payment, reversal, correction note, weight, upload, catalog add, owner, pet and employee creation.

### BUG-003 — Activating or deactivating a catalog entry discards the open form
- Severity: S3
- Status: Verified
- Scenario: W02
- Role and viewport: Administrator, default desktop
- Steps:
  1. On **Services**, press **Edit** on one service and change its name without saving.
  2. Press **Deactivate** (and confirm) or **Activate** on another service.
- Expected (TASK.md §5.3; not stated explicitly): the edit in progress is kept.
- Actual: the form returns to an empty **New entry**; the change is lost without warning. A half-typed new entry is cleared too. Medications use the same component (not tried there).
- Reproduced: 2 of 2 for an edit, 1 of 1 for a new entry
- Evidence: `BUG-catalog-edit-before-toggle.png`, `BUG-catalog-edit-after-toggle.png`
- Cause: `apply()` in `CatalogPage` handled both saving and activate/deactivate, and reset the form after any successful request.
- Fix (frontend only): the form is reset only after a successful Add or Save, and by Cancel. Activate and Deactivate still reload the list but leave the form as it is, also when the toggled entry is the one being edited.
- Files: `frontend/src/CatalogPage.tsx`, `frontend/src/Screens.test.tsx`
- Regression tests (`Screens.test.tsx`):
  - "keeps the catalog edit in progress when another entry is deactivated"
  - "keeps the catalog edit in progress when another entry is activated"
  - "keeps the catalog edit in progress when the edited entry is deactivated"
  - "keeps a half-typed new catalog entry when an entry is deactivated"
- Guard tests (passed before and after): "keeps the catalog form and shows the error when deactivating is refused", "clears the catalog form after a saved edit", and a new cleared-form check in "adds a service to the catalog".
- Results (2026-12-29): before the fix the four regression tests failed (72 of 76 passed). After it, `npm test` 76 of 76 passed, `npm run lint` and `npm run build` passed. Backend tests, `npm run e2e` and browser verification were not part of that fix run. The tests use the Services page; Medications uses the same component.
- Browser verification (2026-12-29, `qa` agent): on Services and Medications the unsaved edit and half-typed entry survived activate and deactivate of another and of the same entry; Save and Cancel still clear the form; Save keeps the active state. Evidence: `FIX-BUG-003-*.png`.

### BUG-004 — A prescription of a deactivated medication cannot be edited
- Severity: S3
- Status: Verified
- Scenario: W09
- Role and viewport: assigned Veterinarian, default desktop
- Steps:
  1. Prescribe a medication. As administrator, deactivate that medication.
  2. As the veterinarian, press **Edit** on the prescription, change the dosage, press **Save prescription**.
- Expected (TASK.md §5.2; the backend keeps the drug on an existing prescription): the change is saved.
- Actual: **Drug** shows "Choose", the deactivated medication is not an option, and the browser blocks the save. No request is sent. A direct `PUT` with the same drug returns 200. The only way through the form is to pick a different drug.
- Reproduced: 2 of 2
- Evidence: `BUG-prescription-deactivated-drug.png`
- Cause: `ItemsSection` filtered the medication catalog to active entries and used that list for the **Drug** select too. When editing, the prescription's deactivated medication had no matching option, so the required select was empty.
- Fix (frontend only): while a prescription is being edited, **Drug** also offers that prescription's current medication if it is deactivated, marked "(deactivated)". New prescriptions, other prescriptions and **Add item** still offer active medications only. The backend rules are unchanged.
- Files: `frontend/src/ItemsSection.tsx`, `frontend/src/Appointments.test.tsx`
- Regression tests (`Appointments.test.tsx`):
  - "saves an edited prescription that keeps its deactivated medication"
  - "offers a deactivated medication only while editing the prescription that has it" (also covers a new prescription, another prescription, Cancel edit and Add item)
- Results (2026-12-29): before the fix both failed (76 of 78 passed; no `PUT` was sent, and the deactivated medication was not offered). After it, `npm test` 78 of 78 passed, `npm run lint` and `npm run build` passed. Backend tests, `npm run e2e` and browser verification were not part of that fix run.
- Browser verification (2026-12-29, `qa` agent): the deactivated drug is shown as "(deactivated)" when editing its prescription and the changed dosage is stored (`PUT` 200); it is not offered for a new prescription, another prescription, after Cancel edit, or in Add item. Evidence: `FIX-BUG-004-*.png`.

### BUG-005 — "Assign doctor" is offered on Closed, Cancelled and Paid appointments
- Severity: S3
- Status: Verified
- Scenario: W08
- Role and viewport: Administrator, default desktop
- Steps:
  1. Have a Closed, Cancelled or Paid appointment with a doctor. Deactivate that doctor.
  2. Open the appointment, choose another doctor, press **Assign doctor**.
- Expected (TASK.md §4, Closed is terminal; §8, doctor until treatment starts): no assignment form or prompt.
- Actual: "The assigned doctor can no longer treat. Assign another." and the form are shown. The server refuses with "The doctor can be changed only before treatment." No data changes.
- Reproduced: Closed, Cancelled and Paid, 1 of 1 each
- Evidence: `BUG-assign-doctor-closed.png`, `DOCTOR-inactive-cancelled.png`, `DOCTOR-inactive-paid.png`
- Cause: `AppointmentPage` showed the alert, and offered the form to administrators, whenever `doctorAvailable` was false, without looking at the status. `AppointmentService.AssignDoctorAsync` allows assignment only in Booking and CheckIn, or in InProgress, OnHold and Ready to replace a doctor who cannot treat.
- Fix (frontend only): the form is offered in Booking and CheckIn as before, and in InProgress, OnHold and Ready only when the doctor cannot treat. The alert is shown only in those five states and only when the doctor cannot treat. The server is unchanged.
- Not changed: the server also accepts an assignment in InProgress, OnHold and Ready when no doctor is assigned. The UI did not offer it before and does not now (`doctorAvailable` is true with no doctor).
- Files: `frontend/src/AppointmentPage.tsx`, `frontend/src/Appointments.test.tsx`
- Regression tests (`Appointments.test.tsx`):
  - "offers no doctor assignment on a Paid appointment whose doctor cannot treat" (also Closed, Cancelled)
- Guard tests (passed before and after): "offers doctor assignment on a InProgress appointment only when the doctor cannot treat" (also OnHold, Ready)
- Results (2026-12-29): before the fix the three regression tests failed (81 of 84 passed; the alert was shown). After it, `npm test` 84 of 84 passed, `npm run lint` and `npm run build` passed. Backend tests, `npm run e2e` and browser verification were not part of that fix run.
- Browser verification (2026-12-29, `qa` agent): with the doctor deactivated, Paid, Closed and Cancelled show no alert and no form; Booking, CheckIn and InProgress do; assigning another doctor to the InProgress visit returned 200. Evidence: `FIX-BUG-005-*.png`.

### BUG-006 — A deactivated assigned doctor is shown as "Not assigned" in the form
- Severity: S3
- Status: Verified
- Scenario: W06
- Role and viewport: Administrator, default desktop
- Steps:
  1. Book a visit with a doctor, then deactivate the doctor.
  2. Open the visit. Change only the complaint and press **Save booking**.
- Expected (TASK.md §5.2): the form shows the assigned doctor, or says why it cannot.
- Actual: the header names the doctor but the **Doctor** field shows "Not assigned". Saving is refused with "The doctor must be an active veterinarian.", because the old doctor is still sent. Choosing another doctor works around it.
- Reproduced: display 4 of 4 appointments; refused save 1 of 1
- Evidence: `BUG-inactive-doctor-shown-not-assigned.png`, `DOCTOR-inactive-booking.png`
- Cause: `DoctorSelect` offers only the doctors from `GET /api/employees/doctors`, which lists active veterinarians. `BookingSection` kept the assigned doctor's id as the value, but no option matched it, so the browser showed the first one, "Not assigned", while still sending the old id.
- Fix (frontend only): when `doctorAvailable` is false, the form on that appointment also offers its assigned doctor, marked "(can no longer treat)". It stays offered after another doctor is chosen, until that change is saved. The new booking form, the list filter and other appointments are unchanged. The server still refuses to save or assign that doctor, and the form shows its message.
- Files: `frontend/src/DoctorSelect.tsx`, `frontend/src/BookingSection.tsx`, `frontend/src/Appointments.test.tsx`
- Regression tests (`Appointments.test.tsx`):
  - "shows the assigned doctor who cannot treat in the Booking form until another is saved" (also CheckIn)
  - "sends the assigned doctor who cannot treat unchanged and shows the refusal"
  - "offers a doctor who cannot treat only on the appointment assigned to them"
- Results (2026-12-29): before the fix the four new test cases failed (84 of 88 passed). After it, `npm test` 88 of 88 passed, `npm run lint` and `npm run build` passed. Backend tests, `npm run e2e` and browser verification were not part of that fix run.
- Browser verification (2026-12-29, `qa` agent): Booking and CheckIn forms show "(can no longer treat)"; saving with that doctor is refused (400) and keeps the selection; choosing another saves; the new booking form, list filter and an unassigned visit do not offer the inactive doctor. Evidence: `FIX-BUG-006-*.png`.

### BUG-007 — An edit that overlaps archiving changes the archived pet
- Severity: S3
- Status: Verified
- Scenario: W03
- Role and viewport: Administrator, two concurrent requests
- Steps:
  1. In the QA database only, run `SELECT Id FROM Pets WITH (UPDLOCK, HOLDLOCK) WHERE Id=<pet>` in a transaction held for 20 s.
  2. Send `DELETE /api/pets/<pet>`; 4 s later send `PUT /api/pets/<pet>?client=second` with a new coloring. The query string stops one browser from queueing the two requests.
  3. Let the transaction end.
- Expected (TASK.md §5.1; the API refuses changes to an archived pet): the edit is refused.
- Actual: both return 200 and the archived pet holds the new coloring. The same edit sent afterwards returns 409.
- Reproduced: 3 of 3 with the lock. Without it the window is very small and was not hit.
- Evidence: `BUG-pet-edit-archive-race.png`; `sys.dm_exec_requests` showed the edit's `UPDATE [Pets] SET [Coloring]` blocked behind the archive's uncommitted `UPDATE [Pets] SET [ArchivedAt]`
- Related, not tested: owner update has the same check-then-save without a lock
- Cause: `PetService.ArchiveAsync` runs in a transaction holding the scheduling lock, but `UpdateAsync` and `AddWeightAsync` checked `ArchivedAt` and saved without it, so archiving could commit between their check and their save.
- Fix (backend only): both now run in a unit-of-work transaction holding the same scheduling lock, taken before the pet is read, as registration and transfer do. A refused lock answers 409 "Someone else is changing this. Try again." No schema, migration or API contract change. These two requests now wait for other holders of that lock.
- Files: `backend/src/VeterinaryClinic.Api/Application/Services/PetService.cs`, `backend/tests/VeterinaryClinic.Api.Tests/ConcurrencyTests.cs`
- Regression tests (`ConcurrencyTests.cs`):
  - "EditOverlappingArchiving_IsRefusedAndLeavesTheArchivedPetUnchanged"
  - "WeighingOverlappingArchiving_IsRefusedAndAddsNoWeight"
- Results (2026-12-29): before the fix both failed (409 expected; the edit returned 200 and the weighing 204). After it, both passed in 10 of 10 repeated runs and in the full run, `dotnet test VeterinaryClinic.slnx` 408 of 408 passed, and `dotnet format --verify-no-changes` passed. Frontend tests and `npm run e2e` were not run in that fix run. The main session reran the backend suite afterwards: 408 of 408 passed.
- Browser verification (2026-12-29): **interrupted, not passed.** A `qa` agent was repeating W03 and the pet part of W04 (edit, weights, archive, restore, stale second tab) when it was stopped at the user's request before giving a final report. It had saved `FIX-BUG-007-01` to `FIX-BUG-007-09`, which have not been reviewed and are not counted as a result. Its last message said the photo upload and the refusal to archive a pet with an open visit were still to run. The lock-timed race was not repeated in the QA environment against the fixed build. The fix rests on the two automated concurrency tests.
- Same pattern, not changed: pet photo upload (`FileService.AddPhotoAsync` checks `ArchivedAt` and saves without the lock) and owner update against owner archive (`OwnerService.UpdateAsync`). Neither was reproduced. Pet and owner restore also run without the lock, but make no check that archiving could invalidate in the same way; an overlap only decides which of the two requests wins.
- Stage 2 checkpoint (2026-12-29): **passed.** `qa` agent: edit, weights, archive, restore, transfer, owner archive and restore, stale tab (both 409), photo upload, archiving refused with an open visit. Main session: lock-timed race against the fixed build, 2 of 2: edit and weighing waited for the archive, then answered 409 with nothing stored. Evidence: `STAGE2-BUG-007-*.png`. The interrupted run's `FIX-BUG-007-*` images are supporting evidence only.

### BUG-008 — The appointment list keeps the previous rows while a new filter loads or fails
- Severity: S4
- Status: Verified (fixed in INC-21). It was confirmed with a delayed and an aborted request.
- Scenario: R07
- Role and viewport: Administrator, default desktop
- Steps:
  1. With several appointments listed, delay the filtered `GET /api/appointments?…` and change **Status**.
  2. Separately, abort that request and change **Status**.
- Expected (TASK.md §5.2): the table matches the selected filter, or is clearly loading or empty.
- Actual: the previous rows stay, with no loading sign; after the failure they stay under "The request failed. Try again." An older slow response does not overwrite a newer one.
- Reproduced: 1 of 1 each
- Evidence: `BUG-stale-rows-while-loading.png`, `BUG-stale-rows-after-failed-filter.png`
- Cause: the list kept the data of the last successful request while the request for the new filters was unanswered or after it failed.
- Fix (frontend only, INC-21): the results are a separate component keyed by the request for the selected filters, so they start empty for each one. "Loading..." is shown until the answer arrives. `useLoaded` is unchanged.
- Files: `frontend/src/AppointmentList.tsx`, `frontend/src/Appointments.test.tsx`
- Regression tests (`Appointments.test.tsx`):
  - "shows loading, and no rows or empty message, until the first request is answered"
  - "shows no earlier rows while the selected filter is loading"
  - "shows only the error when the filtered request is refused, and clears it on success"
  - "shows only the error when the filtered request is broken off, and clears it on success" (simulated by an unreadable response)
  - "keeps the result of the later filter when an earlier request answers late" (passed before the fix too)
  - "returns to sign-in when the session has ended on a filtered request" (passed before the fix too)
- Results (2026-12-30): before the fix 4 of the 6 new tests failed. After it, `npm test` 94 of 94, `npm run lint` and `npm run build` passed.
- Browser verification (2026-12-30): **passed.** Run by the main session with Playwright MCP, not the `qa` agent, which cannot delay or abort requests. Isolated QA environment, `qa.admin`, synthetic data, default desktop viewport; screenshots 02 to 07 reviewed by the main session, then reviewed and approved by the user.
  - Delayed `?status=Booking`: no rows, "Loading...", no empty message or error; after release, only the two Booking rows.
  - Aborted `?status=Cancelled`: the error only; no rows, loading or empty message. A later successful filter cleared the error.
  - Earlier request answered after a later one: only the later filter's row remained.
  - Successful filter with no matches: "No appointments." only.
  - Not repeated in the browser: the ended session and the other `useLoaded` screens, which rest on the automated tests.
  - A first pass stopped partway because the test script left its abort rule in place; the results are from the complete rerun.
  - Evidence: `VERIFY-BUG-008-01-unfiltered.png` to `VERIFY-BUG-008-07-empty-result.png`
