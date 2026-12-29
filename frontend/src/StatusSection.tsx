import { useState } from 'react'
import { send } from './api'
import type { Status } from './appointments'
import type { Role } from './auth'
import { takesPart, type SectionProps } from './visit'

type Action = { from: Status; to: Status; role: Role; label: string; confirm?: string }

// Which buttons to offer. The backend state machine decides what is allowed.
const actions: readonly Action[] = [
  { from: 'Booking', to: 'CheckIn', role: 'Administrator', label: 'Check in' },
  { from: 'CheckIn', to: 'InProgress', role: 'Veterinarian', label: 'Start treatment' },
  { from: 'InProgress', to: 'OnHold', role: 'Veterinarian', label: 'Put on hold' },
  { from: 'OnHold', to: 'InProgress', role: 'Veterinarian', label: 'Resume' },
  { from: 'InProgress', to: 'Ready', role: 'Veterinarian', label: 'Ready for discharge', confirm: 'Mark this visit as ready for discharge?' },
  { from: 'Ready', to: 'Paid', role: 'Administrator', label: 'Mark as paid', confirm: 'Mark this appointment as paid?' },
  { from: 'Paid', to: 'Closed', role: 'Administrator', label: 'Close', confirm: 'Close this appointment? A closed appointment cannot be reopened.' },
]

function StatusSection({ appointment, role, run }: SectionProps) {
  const [reason, setReason] = useState('')
  const url = `/api/appointments/${appointment.id}/transitions`
  const offered = actions.filter(
    (a) => a.from === appointment.status && a.role === role && takesPart(appointment, role),
  )
  // Says who takes the next step when it is not the viewer.
  const waiting = offered.length === 0 ? actions.filter((a) => a.from === appointment.status) : []
  const who =
    waiting[0]?.role === 'Administrator'
      ? 'an administrator'
      : appointment.doctorName
        ? `the assigned veterinarian (${appointment.doctorName})`
        : 'a veterinarian, who must be assigned first'
  // A started visit can be cancelled only without clinical records; the server decides.
  const cancellable =
    role === 'Administrator' && ['Booking', 'CheckIn', 'InProgress', 'OnHold'].includes(appointment.status)

  const reversible = role === 'Administrator' && !['Booking', 'Closed', 'Cancelled'].includes(appointment.status)

  return (
    <section className="card">
      {waiting.length > 0 && (
        <p className="muted">
          Next step ({waiting.map((a) => a.label).join(' or ')}) is taken by {who}.
        </p>
      )}
      {(appointment.status === 'Closed' || appointment.status === 'Cancelled') && (
        <p className="muted">This appointment is {appointment.status.toLowerCase()}. Its status cannot change.</p>
      )}
      {(offered.length > 0 || reversible) && (
        <div className="actions">
          {offered.map((a) => (
            <button
              key={a.to}
              type="button"
              className="button--primary"
              onClick={() => {
                if (!a.confirm || window.confirm(a.confirm)) void run(send('POST', url, { to: a.to }))
              }}
            >
              {a.label}
            </button>
          ))}
          {reversible && (
            <button
              type="button"
              onClick={() => {
                if (window.confirm('Roll this appointment back one step?'))
                  void run(send('POST', `/api/appointments/${appointment.id}/rollback`))
              }}
            >
              Roll back one step
            </button>
          )}
        </div>
      )}
      {cancellable && (
        <form
          className={offered.length > 0 || reversible ? 'form-inline divided' : 'form-inline'}
          aria-label="Cancel appointment"
          onSubmit={(event) => {
            event.preventDefault()
            if (window.confirm('Cancel this appointment? This cannot be undone.'))
              void run(send('POST', url, { to: 'Cancelled', reason }))
          }}
        >
          <label>
            Cancellation reason
            <input required maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
          </label>
          <button type="submit" className="button--danger">
            Cancel appointment
          </button>
        </form>
      )}
    </section>
  )
}

export default StatusSection
