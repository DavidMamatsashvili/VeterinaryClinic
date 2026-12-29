import { useState } from 'react'
import { listAppointments, statuses, when } from './appointments'
import type { Role } from './auth'
import DoctorSelect from './DoctorSelect'
import Errors from './Errors'
import Icon from './Icon'
import { useLoaded } from './useLoaded'
import PageHeader from './PageHeader'
import StatusBadge from './StatusBadge'

function AppointmentList({ role, onSessionEnded }: { role: Role; onSessionEnded: () => void }) {
  const [filter, setFilter] = useState({ status: '', date: '', doctorId: '', pet: '' })
  const query = new URLSearchParams(Object.entries(filter).filter(([, value]) => value)).toString()
  const url = query ? `?${query}` : ''
  const { data, errors } = useLoaded(() => listAppointments(url), url, onSessionEnded)

  return (
    <section className="page">
      <PageHeader title="Appointments">
        {role === 'Administrator' && (
          <a className="button button--primary" href="#/appointments/new">
            <Icon name="calendar" />
            Book appointment
          </a>
        )}
      </PageHeader>
      <div className="card filters">
        <label>
          Status
          <select value={filter.status} onChange={(e) => setFilter({ ...filter, status: e.target.value })}>
            <option value="">Any</option>
            {statuses.map((status) => (
              <option key={status}>{status}</option>
            ))}
          </select>
        </label>
        <label>
          Date
          <input type="date" value={filter.date} onChange={(e) => setFilter({ ...filter, date: e.target.value })} />
        </label>
        {role === 'Administrator' && (
          <DoctorSelect
            label="Doctor filter"
            value={filter.doctorId}
            onChange={(doctorId) => setFilter({ ...filter, doctorId })}
            onSessionEnded={onSessionEnded}
          />
        )}
        <label>
          Pet name
          <input value={filter.pet} onChange={(e) => setFilter({ ...filter, pet: e.target.value })} />
        </label>
      </div>
      <Errors messages={errors} />
      {data?.length === 0 && <p className="empty">No appointments.</p>}
      {data && data.length > 0 && (
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>When</th>
                <th>Pet</th>
                <th>Owner</th>
                <th>Doctor</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              {data.map((a) => (
                <tr key={a.id}>
                  <td>
                    <a href={`#/appointments/${a.id}`}>{when(a.startsAt)}</a>
                  </td>
                  <td>{a.petName}</td>
                  <td>{a.ownerName}</td>
                  <td>{a.doctorName}</td>
                  <td>
                    <StatusBadge status={a.status} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

export default AppointmentList
