import type { Appointment } from './appointments'
import type { Role } from './auth'

/** What every part of the appointment page is given. */
export type SectionProps = {
  appointment: Appointment
  role: Role
  /** Sends a change and shows the appointment it returns. Resolves to whether it was accepted. */
  run: (request: Promise<Response>) => Promise<boolean>
  onSessionEnded: () => void
}

/** Clinical entries are made from check-in until the visit is closed or cancelled. */
export const takesRecords = (appointment: Appointment) =>
  !['Booking', 'Closed', 'Cancelled'].includes(appointment.status)

/** Administrators, and the veterinarian the visit is assigned to. */
export const takesPart = (appointment: Appointment, role: Role) =>
  role === 'Administrator' || appointment.assignedToViewer
