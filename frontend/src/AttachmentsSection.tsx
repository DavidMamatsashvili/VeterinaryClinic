import { send } from './api'
import { takesPart, takesRecords, type SectionProps } from './visit'

function AttachmentsSection({ appointment, role, run }: SectionProps) {
  const url = `/api/appointments/${appointment.id}/attachments`

  return (
    <section className="card">
      <h3>Attachments</h3>
      {appointment.attachments.length === 0 && <p className="muted">No attachments.</p>}
      <ul className="list">
        {appointment.attachments.map((file) => (
          <li key={file.id}>
            <a href={`${url}/${file.id}`}>{file.fileName}</a>
          </li>
        ))}
      </ul>
      {appointment.status === 'Booking' && <p className="muted">Files can be added from check-in.</p>}
      {takesRecords(appointment) && takesPart(appointment, role) && (
        <label>
          Add a file (JPEG, PNG or PDF)
          <input
            type="file"
            accept="image/jpeg,image/png,application/pdf"
            onChange={(event) => {
              const input = event.target
              const file = input.files?.[0]
              if (!file) return
              const body = new FormData()
              body.append('file', file)
              void run(send('POST', url, body)).then(() => (input.value = ''))
            }}
          />
        </label>
      )}
    </section>
  )
}

export default AttachmentsSection
