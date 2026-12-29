# Veterinary Clinic — Task Description

Source: `docs/Domains_Veterinary Clinic.pdf`. The document is a starting point. The main goal of the project is to learn the AI SDLC, so functionality may be added or removed.

## 1. Purpose

A web application for managing the daily operations of a veterinary clinic: pet owners, pets, appointments, prescriptions, medications and payments.

It replaces paper cards and Excel with a single system that:

- keeps a full medical history for each pet;
- provides a transparent appointment lifecycle.

## 2. User Roles

| Role | Responsibilities |
|---|---|
| Administrator / Reception | Creates owners and pets, opens appointments, maintains the schedule, issues invoices, performs status rollbacks. |
| Veterinarian | Sees assigned appointments, records diagnosis, prescriptions and medication consumption, fills in the medical record. |
| Pet Owner | Clinic client, linked to their pets and appointments. |

## 3. Domain Entities

| Entity | Attributes |
|---|---|
| Owner | Full name, phone, email, visit history. |
| Pet | Name, species (dog / cat / other), breed, sex, date of birth, weight, coloring, chip/tattoo, photo, owner. |
| Appointment (Visit) | Date and time, pet, owner's complaint, anamnesis, diagnosis, line items, total, status, responsible administrator, assigned doctor, examination notes, attached files (photos, scans, test results). |
| LineItem | Service or medication, quantity, price, performer. |
| Service (price list) | Code, name, duration, price. Examples: examination, vaccination, ultrasound, surgery. |
| Medication / Consumable | SKU, name, dosage form, purchase price, sale price. |
| Prescription | Drug, dosage, frequency, course duration, appointment. |
| Payment | Amount, date, appointment. |
| Employee | Role, rating (the source calls it "rate"), specialization (therapist, surgeon, dentist, etc.). |

The appointment is the central object. One owner has many pets, and each pet belongs to one owner.

Attribute lists may be simplified for learning purposes.

## 4. Appointment Lifecycle

### States

| State | Meaning |
|---|---|
| `Booking` | Appointment is booked. |
| `CheckIn` | Pet is admitted. |
| `InProgress` | Examination or treatment. |
| `OnHold` | Waiting for test results or the owner's decision (`WaitingForResults`). |
| `Ready` | Ready for discharge. |
| `Paid` | Paid. |
| `Closed` | Closed. Terminal. |
| `Cancelled` | Cancelled, before treatment or after a mistaken start. |

### State diagram

```mermaid
stateDiagram-v2
    [*] --> Booking
    Booking --> CheckIn
    CheckIn --> InProgress
    InProgress --> Ready
    Ready --> Paid : balance is zero
    Paid --> Closed
    InProgress --> OnHold
    OnHold --> InProgress
    Booking --> Cancelled : reason required
    CheckIn --> Cancelled : reason required
    InProgress --> Cancelled : started by mistake, nothing recorded
    OnHold --> Cancelled : started by mistake, nothing recorded
    Closed --> [*]
```

### Transition rules

- Forward transitions follow the diagram only; states cannot be skipped.
- Cancellation requires a reason. It is allowed before `InProgress`, and afterwards only for a visit started by mistake, with no clinical records (user decision, 2026-12-28).
- `OnHold` is entered from `InProgress` and returns to `InProgress`.
- Only an administrator can roll back a status, and every rollback is written to the audit log.
- An appointment cannot move to `Paid` while its balance is not zero.
- `Closed` is terminal.

All transition rules must be defined in one state machine service, with an explicit, documented guard for each edge. The backend enforces them.

## 5. Functional Requirements

### 5.1 Owners and pets

- Create, view, update and delete owners and pets, with validation.
- Owner list and owner card showing their pets and appointment timeline.
- Pet card showing full medical history, weight, vaccinations and photos.
- Deletion of owners and pets is a soft delete. Historical appointments and medical records are kept.

Owner archival and pet ownership (user decision, 2026-12-28):

- Deleting an owner archives the record. An owner is never physically deleted.
- Archiving an owner does not archive or delete their pets. Pets and their medical history are preserved.
- An archived owner cannot be given new appointments, and their pets cannot be scheduled until transferred to an active owner.
- Transferring a pet to another owner is an explicit operation.
- Restoring an archived owner restores access to the owner record.
- An owner with open appointments cannot be archived.
- Historical appointments, prescriptions and medical records remain accessible to authorized staff.

Pets (user decision, 2026-12-28):

- A pet's weight is kept as a history. Each entry belongs to a date, and to a visit where there is one, so that changes can be followed over time.
- Deleting a pet archives it, as for owners. An archived pet is never physically deleted and can be restored.
- A pet with open appointments cannot be archived.
- A pet's medical history and earlier appointments stay with the pet when it is transferred.
- An owner's timeline shows only the appointments booked under that owner.

### 5.2 Appointments

- Table of appointments by status, with filters by date, doctor and pet.
- Appointment form for adding services from the price list, medications and prescriptions, with total calculation.
- Recording of complaint, anamnesis, diagnosis and examination notes.
- File attachments (photos, scans, test results).
- Status changes through the lifecycle in section 4.

### 5.3 Catalogs and staff

- Manage services, medications and employees.

Employee accounts (user decision, 2026-12-28):

- Administrators create employee accounts and assign the Administrator or Veterinarian role.
- Administrators can reset an account's password.
- Administrators can activate and deactivate employee accounts. A deactivated employee cannot sign in.
- Existing passwords are never shown or retrievable.
- The employee rating is an optional value from 1 to 5 with at most one decimal place (for example 4.5), entered by an administrator. Nothing is calculated from it, and there is no payroll, salary or performance evaluation.

### 5.4 Totals and payments

- The backend calculates the appointment total from services and medications.
- Payments are recorded against an appointment.

### 5.5 Search

- Search by owner's full name, phone, pet's name and chip number.

### 5.6 Authentication and authorization

- Authentication using JWT or sessions.
- Role-based access control (RBAC), enforced by the backend.

### 5.7 Audit log

- Records who changed an appointment status or amount, and when.

Decisions after the final review (user, 2026-12-28):

- A wrong payment is corrected by a separate reversal entry with a reason, made by an administrator while the appointment is Ready (a Paid one is rolled back first). Original payments are never edited or deleted.
- An error found after Closed leaves the appointment Closed; an administrator records a correction note.
- Appointments, payments and uploaded files are never permanently deleted. This is an approved exception to the CRUD requirement of §6.
- Veterinarians receive no financial data: no purchase or sale prices, service prices, payments, totals or balances.
- A veterinarian sees a pet and its full medical history only through an appointment assigned to them that is not cancelled.
- An administrator can cancel a mistakenly started visit (InProgress, OnHold, or CheckIn after a rollback) with a reason, if no clinical record, item, prescription, attachment, weight or payment has been recorded.
- Clinical entries, prescriptions, attachments and visit weights cannot be made before check-in.
- Appointments of one veterinarian cannot overlap.

## 6. Technical Requirements

- **Frontend:** web UI; React / Next.js is suggested, not mandated.
- **Backend:** REST API providing CRUD with validation for all entities.
- **Database:** relational, with indexes on owner's phone, chip number and pet name.

### Technology decisions

These are explicit project decisions, made in addition to the source document.

#### Mandatory

| Area | Technology |
|---|---|
| Backend programming language | C# |
| Backend framework | ASP.NET Core Web API |
| Backend platform | .NET |
| Database management system | Microsoft SQL Server (MSSQL) |
| Database administration and query tool | SQL Server Management Studio (SSMS) |
| Authentication (decided 2026-12-28) | Cookie sessions |

#### Preferred

| Area | Technology |
|---|---|
| Data access (ORM) | Entity Framework Core |

#### Architecture

- The backend uses the Repository Pattern with interfaces and dependency injection (mandatory, decided 2026-12-28). The detailed rules are in `.claude/rules/backend.md`.

## 7. Open Questions

The source document does not define the following. They should be answered before the affected parts are implemented.

### Lifecycle and payments

1. Can a rollback go back one step only, or to any earlier state? Can `Cancelled` be rolled back? (`Closed` is assumed to be final, even for administrators.)
2. What happens to existing payments when a `Paid` appointment is rolled back?
3. Which role may perform each forward transition?
4. Are partial payments, overpayments and refunds supported? "Non-zero balance" also blocks `Paid` after an overpayment.
5. In which states can line items still be edited?

### Scope

6. Do pet owners log in to the application, or are they only records managed by staff?
7. How are vaccinations recorded: as a separate record, or derived from vaccination services?
8. Is weight a single current value, or a history per visit? — Answered 2026-12-28: a history (see §5.1).
9. Is an invoice a stored document, or only a view of the appointment total?
10. Does schedule management need working hours and double-booking checks?
11. Is medication stock tracked, or only consumption per appointment?
12. What does an employee's "rate" represent? — Answered 2026-12-28: a rating from 1 to 5 (see §5.3).

### Technology

13. Which authentication method will be used: JWT or sessions? (The backend and database technologies are decided in section 6.) — Answered 2026-12-28: cookie sessions.

## 8. Assumptions

These are proposed defaults, not requirements from the source document.

- A line item stores its price at the time it is added, so later price list changes do not alter historical totals.
- Balance equals the appointment total minus the sum of its payments.

Defaults applied while implementing, where the source is silent. The user confirmed them on 2026-12-28, as changed by the decisions above:

- Who takes each step: Administrator: check in, cancel, mark paid, close. Assigned veterinarian: start, hold, resume, ready.
- Schedule: No working-hours or double-booking checks.
- Editing: Booking details in Booking; doctor until treatment starts; line items in InProgress and OnHold; clinical record, prescriptions, attachments and visit weight from check-in until Closed or Cancelled.
- Payments: Recorded by an administrator in Ready, partial allowed, never above the balance, no correction or refund. The total cannot be lowered below what was paid.
- Rollback: Administrator only, one step, never from Closed or Cancelled; payments stay; a started visit can be cancelled only if nothing was recorded.
- Invoice: A view of the appointment from Ready onwards, not a stored document.
- Medication stock: Not tracked; only consumption.
- Vaccinations: Derived from line items whose service was marked as a vaccination when added.
- Catalogs: Service codes and SKUs are unique.
- Files: JPEG, PNG and PDF up to 10 MB, kept on disk and never removed; a pet may have several photos.
- Transfer: Open means not Closed and not Cancelled; a pet with open appointments cannot be transferred.
