import { useState, type SubmitEvent } from 'react'
import { bookAppointment } from './appointments'
import DoctorSelect from './DoctorSelect'
import Errors from './Errors'
import PageHeader from './PageHeader'
import { useSingleSubmit } from './useSingleSubmit'

function BookAppointment({ petId, onSessionEnded }: { petId: number; onSessionEnded: () => void }) {
  const [startsAt, setStartsAt] = useState('')
  const [complaint, setComplaint] = useState('')
  const [duration, setDuration] = useState('30')
  const [doctorId, setDoctorId] = useState('')
  const [errors, setErrors] = useState<string[]>([])

  const once = useSingleSubmit()

  async function book() {
    const result = await bookAppointment({
      petId,
      startsAt,
      complaint,
      doctorId: doctorId ? Number(doctorId) : null,
      durationMinutes: Number(duration),
    })
    if (result.status === 'ok') window.location.hash = `#/appointments/${result.data.id}`
    else if (result.status === 'signedOut') onSessionEnded()
    else setErrors(result.messages)
  }

  function submit(event: SubmitEvent) {
    event.preventDefault()
    void once(book)
  }

  return (
    <section className="page narrow">
      <PageHeader title="Book appointment" back={{ href: `#/pets/${petId}`, label: 'Back to the pet' }} />
      <form className="card" onSubmit={submit}>
        <div className="form-grid">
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
          <DoctorSelect label="Doctor" value={doctorId} onChange={setDoctorId} onSessionEnded={onSessionEnded} />
        </div>
        <Errors messages={errors} />
        <button type="submit">Book</button>
      </form>
    </section>
  )
}

export default BookAppointment
