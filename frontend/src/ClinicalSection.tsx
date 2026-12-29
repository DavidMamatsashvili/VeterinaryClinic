import { useState, type SubmitEvent } from 'react'
import { send } from './api'
import { takesRecords, type SectionProps } from './visit'

const fields = [
  ['complaint', 'Complaint'],
  ['anamnesis', 'Anamnesis'],
  ['diagnosis', 'Diagnosis'],
  ['examinationNotes', 'Examination notes'],
] as const

function ClinicalSection({ appointment, role, run }: SectionProps) {
  const [values, setValues] = useState({
    complaint: appointment.complaint,
    anamnesis: appointment.anamnesis ?? '',
    diagnosis: appointment.diagnosis ?? '',
    examinationNotes: appointment.examinationNotes ?? '',
  })
  const [kilograms, setKilograms] = useState('')
  const url = `/api/appointments/${appointment.id}`

  if (role !== 'Veterinarian' || !appointment.assignedToViewer || !takesRecords(appointment)) {
    return (
      <section className="card">
        <h3>Clinical record</h3>
        <dl className="details">
          {fields.map(([key, label]) => (
            <div key={key}>
              <dt>{label}</dt>
              <dd>{appointment[key] ?? 'Not recorded'}</dd>
            </div>
          ))}
        </dl>
      </section>
    )
  }

  function save(event: SubmitEvent) {
    event.preventDefault()
    void run(send('PUT', `${url}/clinical`, values))
  }

  return (
    <section className="card">
      <h3>Clinical record</h3>
      <form aria-label="Clinical record" onSubmit={save}>
        <div className="form-grid">
          {fields.map(([key, label]) => (
            <label key={key}>
              {label}
              <textarea
                required={key === 'complaint'}
                maxLength={key === 'complaint' ? 2000 : 4000}
                value={values[key]}
                onChange={(e) => setValues({ ...values, [key]: e.target.value })}
              />
            </label>
          ))}
        </div>
        <button type="submit">Save record</button>
      </form>
      <form
        className="form-inline divided"
        aria-label="Weight at visit"
        onSubmit={(event) => {
          event.preventDefault()
          void run(send('POST', `${url}/weight`, { kilograms: Number(kilograms) })).then((ok) => ok && setKilograms(''))
        }}
      >
        <label>
          Weight today (kg)
          <input
            type="number"
            required
            min="0.001"
            max="2000"
            step="0.001"
            value={kilograms}
            onChange={(e) => setKilograms(e.target.value)}
          />
        </label>
        <button type="submit">Record weight</button>
      </form>
    </section>
  )
}

export default ClinicalSection
