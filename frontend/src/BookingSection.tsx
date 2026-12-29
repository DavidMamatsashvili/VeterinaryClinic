import { useState, type SubmitEvent } from 'react'
import { send } from './api'
import DoctorSelect from './DoctorSelect'
import type { SectionProps } from './visit'

/** The administrator edits a booking, and assigns the doctor until treatment starts. */
function BookingSection({ appointment, run, onSessionEnded }: SectionProps) {
  const [startsAt, setStartsAt] = useState(appointment.startsAt.slice(0, 16))
  const [complaint, setComplaint] = useState(appointment.complaint)
  const [doctorId, setDoctorId] = useState(String(appointment.doctorId ?? ''))
  const [duration, setDuration] = useState(String(appointment.durationMinutes))
  const booking = appointment.status === 'Booking'
  const url = `/api/appointments/${appointment.id}`

  function save(event: SubmitEvent) {
    event.preventDefault()
    void run(
      booking
        ? send('PUT', url, {
            startsAt,
            complaint,
            doctorId: doctorId ? Number(doctorId) : null,
            durationMinutes: Number(duration),
          })
        : send('PUT', `${url}/doctor`, { doctorId: doctorId ? Number(doctorId) : null }),
    )
  }

  return (
    <form className="card" aria-label="Booking" onSubmit={save}>
      <h3>{booking ? 'Booking details' : 'Assigned doctor'}</h3>
      <div className="form-grid">
        {booking && (
          <>
            <label>
              Date and time
              <input type="datetime-local" required value={startsAt} onChange={(e) => setStartsAt(e.target.value)} />
            </label>
            <label>
              Duration (minutes)
              <input
                type="number"
                required
                min="5"
                max="480"
                value={duration}
                onChange={(e) => setDuration(e.target.value)}
              />
            </label>
            <label className="full">
              Complaint
              <textarea required maxLength={2000} value={complaint} onChange={(e) => setComplaint(e.target.value)} />
            </label>
          </>
        )}
        <DoctorSelect
          label="Doctor"
          value={doctorId}
          onChange={setDoctorId}
          onSessionEnded={onSessionEnded}
          unavailable={
            appointment.doctorAvailable
              ? undefined
              : { id: appointment.doctorId!, fullName: appointment.doctorName! }
          }
        />
      </div>
      <button type="submit">{booking ? 'Save booking' : 'Assign doctor'}</button>
    </form>
  )
}

export default BookingSection
