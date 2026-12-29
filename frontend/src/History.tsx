import { toResult } from './api'
import { when, type Appointment } from './appointments'
import Errors from './Errors'
import { useLoaded } from './useLoaded'
import StatusBadge from './StatusBadge'

/** The visits of a pet, or those booked under an owner, latest first. */
function History({ url, onSessionEnded }: { url: string; onSessionEnded: () => void }) {
  const { data, errors } = useLoaded(() => toResult<Appointment[]>(fetch(url)), url, onSessionEnded)

  return (
    <section className="card">
      <h3>Visit history</h3>
      <Errors messages={errors} />
      {data?.length === 0 && <p className="muted">No visits.</p>}
      <ul className="list">
        {data?.map((a) => (
          <li key={a.id}>
            <a href={`#/appointments/${a.id}`}>{when(a.startsAt)}</a>
            <strong>{a.petName}</strong>
            <StatusBadge status={a.status} />
            <span className="detail">{a.complaint}</span>
            {a.diagnosis && <span className="detail">Diagnosis: {a.diagnosis}</span>}
            {a.items.length > 0 && <span className="detail">Items: {a.items.map((i) => i.name).join(', ')}.</span>}
            {a.prescriptions.length > 0 && (
              <span className="detail">
                Prescribed:{' '}
                {a.prescriptions
                  .map((p) => `${p.medicationName} (${p.dosage}, ${p.frequency}, ${p.durationDays} days)`)
                  .join('; ')}
                .
              </span>
            )}
            {a.attachments.map((file) => (
              <a key={file.id} href={`/api/appointments/${a.id}/attachments/${file.id}`}>
                {file.fileName}
              </a>
            ))}
          </li>
        ))}
      </ul>
    </section>
  )
}

export default History
