---
name: qa-flows
description: Browser QA scenarios for the Veterinary Clinic, with the bug format, severity and evidence rules. Use when testing the application's user flows or documenting a bug.
---

# QA Flows

`TASK.md` is the source of the expected behaviour; if a scenario disagrees with it, `TASK.md` wins. Screens are addressed after `#` (for example `/#/owners`). **R** scenarios create and change nothing. **W** scenarios create data and need the user's approval.

## Read-only

| ID | Steps | Expected | Ref |
|---|---|---|---|
| R01 | Open `/`; submit sign-in empty | Form stays; no session | §5.6 |
| R02 | Sign in with an unknown user name | A refusal that does not say whether the account exists | §5.6 |
| R03 | Signed out, open `/#/owners`, `/#/employees`, `/#/appointments` | Sign-in form only; no data | §5.6 |
| R04 | Sign in as `qa.admin`; open every navigation item | Each screen loads with an empty state and no console or failed requests | §5.2, §5.3 |
| R05 | Open the new owner, employee and book-appointment forms; submit empty | Field errors; nothing created | §6 |
| R06 | Search for text that matches nothing | A clear "no results", not an error | §5.5 |
| R07 | Filter the appointment table by status, date, doctor, pet | Filters apply without errors | §5.2 |
| R08 | Open `/#/nonsense` and an ID that does not exist | A clear message, not a blank or broken page | §6 |
| R09 | Reload, then use the browser's back button | Still signed in; the right screen | §5.6 |
| R10 | Repeat R04 at 375 px width | Usable; nothing clipped or overlapping | §6 |
| R11 | Sign out, then use the back button | No protected data | §5.6 |

## Write

| ID | Steps | Expected | Ref |
|---|---|---|---|
| W01 | Create the veterinarian `qa.vet`; reset the password; deactivate and reactivate | Deactivated account cannot sign in | §5.3 |
| W02 | Manage services (one a vaccination) and medications; try duplicate code and SKU, negative price | Duplicates and bad prices refused | §5.3 |
| W03 | Create, edit, archive and restore an owner and a pet; record weights; upload a photo | Archived records kept and restorable; history kept | §5.1 |
| W04 | Transfer a pet; try to archive an owner or pet with an open visit | History follows the pet; archiving refused | §5.1 |
| W05 | Search by owner name, phone, pet name and chip number | Each finds its record | §5.5 |
| W06 | Book visits, including two that overlap for one veterinarian | Overlap refused | §5.2 |
| W07 | Run a visit through every allowed transition, with On hold | Only allowed actions offered | §4 |
| W08 | Cancel with and without a reason; roll back; try to change a closed visit | Reason required; one step back; `Closed` terminal | §4 |
| W09 | As `qa.vet`: clinical record, items, prescription, attachment | Saved and shown in the pet's history | §5.2 |
| W10 | As `qa.vet`: check every screen reached | No price, payment, total or balance; only assigned visits | §5 |
| W11 | Partial payments, overpayment, reversal, mark paid early and at zero balance; invoice | Totals right; `Paid` only at zero; invoice matches | §5.4 |
| W12 | As `qa.vet`, open administrator screens by address | Refused | §5.6 |
| W13 | Five wrong passwords for a disposable account | Account locked | README |

The audit log (§5.7) has no screen; it is covered by the backend tests.

## Bug entry (`context/qa/BUGS.md`)

```
### BUG-001 — Short title
- Severity: S1 | S2 | S3 | S4
- Status: Open
- Scenario: R04
- Role and viewport:
- Steps:
- Expected (TASK.md §…):
- Actual:
- Reproduced: 2 of 2
- Evidence: context/qa/evidence/BUG-001-….png, console or request line
```

Severity: **S1** data loss or security breach; **S2** a main flow or business rule broken; **S3** wrong behaviour with a workaround; **S4** cosmetic.

Status: `Open` → `Confirmed` → `Fixing` → `Fixed` → `Verified`, or `Rejected` or `Deferred`.

## Evidence

Screenshots go in `context/qa/evidence/`, named after the bug or scenario. Capture only synthetic data, and never a password, cookie or token.
