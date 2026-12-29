import { useState, type SubmitEvent } from 'react'
import { send, toResult } from './api'
import type { LineItem } from './appointments'
import { useLoaded } from './useLoaded'
import { useSingleSubmit } from './useSingleSubmit'
import { takesPart, takesRecords, type SectionProps } from './visit'

type Entry = { id: number; name: string; isActive: boolean; isVaccination?: boolean }
type Employee = { id: number; fullName: string; isActive: boolean }

const load = (url: string) => () => toResult<Entry[]>(fetch(url))

const noDrug = { medicationId: '', dosage: '', frequency: '', durationDays: '' }

/** Who performed an item; offered to administrators, who may see the employees. */
function Performer({
  value,
  onChange,
  onSessionEnded,
}: {
  value: string
  onChange: (value: string) => void
  onSessionEnded: () => void
}) {
  const { data } = useLoaded(() => toResult<Employee[]>(fetch('/api/employees')), 'employees', onSessionEnded)

  return (
    <label>
      Performer
      <select value={value} onChange={(e) => onChange(e.target.value)}>
        <option value="">The assigned doctor</option>
        {data
          ?.filter((e) => e.isActive)
          .map((e) => (
            <option key={e.id} value={e.id}>
              {e.fullName}
            </option>
          ))}
      </select>
    </label>
  )
}

function Quantity({ item, onSave }: { item: LineItem; onSave: (quantity: number) => void }) {
  const [value, setValue] = useState(String(item.quantity))

  return (
    <form
      aria-label={`Quantity of ${item.name}`}
      onSubmit={(event) => {
        event.preventDefault()
        onSave(Number(value))
      }}
    >
      <input
        aria-label={`New quantity of ${item.name}`}
        type="number"
        required
        min="0.001"
        step="0.001"
        value={value}
        onChange={(e) => setValue(e.target.value)}
      />
      <button type="submit">Update</button>
    </form>
  )
}

/** Services, medications and prescriptions of the visit. Amounts come from the server. */
function ItemsSection({ appointment, role, run, onSessionEnded }: SectionProps) {
  const services = useLoaded(load('/api/services'), 'services', onSessionEnded).data?.filter((e) => e.isActive)
  const catalog = useLoaded(load('/api/medications'), 'medications', onSessionEnded).data
  const medications = catalog?.filter((e) => e.isActive)
  const [choice, setChoice] = useState('')
  const [quantity, setQuantity] = useState('1')
  const [performerId, setPerformerId] = useState('')
  const [drug, setDrug] = useState(noDrug)
  const [editing, setEditing] = useState<number>()
  // A prescription keeps its drug after deactivation, so editing it still offers that one.
  const ownMedicationId = appointment.prescriptions.find((p) => p.id === editing)?.medicationId
  const drugs = catalog?.filter((e) => e.isActive || e.id === ownMedicationId)
  const addItemOnce = useSingleSubmit()
  const prescribeOnce = useSingleSubmit()
  const url = `/api/appointments/${appointment.id}`
  const admin = role === 'Administrator'
  const treating =
    (appointment.status === 'InProgress' || appointment.status === 'OnHold') && takesPart(appointment, role)
  const prescribing = role === 'Veterinarian' && appointment.assignedToViewer && takesRecords(appointment)

  function addItem(event: SubmitEvent) {
    event.preventDefault()
    const [kind, id] = choice.split(':')
    // `send` is called inside, so that an ignored submission sends nothing.
    void addItemOnce(() =>
      run(
        send('POST', `${url}/items`, {
          [kind]: Number(id),
          quantity: Number(quantity),
          ...(performerId ? { performerId: Number(performerId) } : {}),
        }),
      ),
    )
  }

  function stopEditing() {
    setEditing(undefined)
    setDrug(noDrug)
  }

  function prescribe(event: SubmitEvent) {
    event.preventDefault()
    const body = { ...drug, medicationId: Number(drug.medicationId), durationDays: Number(drug.durationDays) }
    void prescribeOnce(async () => {
      const request = editing
        ? send('PUT', `${url}/prescriptions/${editing}`, body)
        : send('POST', `${url}/prescriptions`, body)
      if (await run(request)) stopEditing()
    })
  }

  return (
    <>
      <section className="card">
        <h3>Services and medications</h3>
        <div className="table-scroll">
          <table aria-label="Items">
            <thead>
              <tr>
                <th>Item</th>
                <th>Quantity</th>
                {admin && <th>Price</th>}
                {admin && <th>Amount</th>}
                <th>Performer</th>
              </tr>
            </thead>
            <tbody>
              {appointment.items.map((item) => (
                <tr key={item.id}>
                  <td>{item.name}</td>
                  <td>
                    {treating ? (
                      <Quantity
                        key={item.quantity}
                        item={item}
                        onSave={(q) => void run(send('PUT', `${url}/items/${item.id}`, { quantity: q }))}
                      />
                    ) : (
                      item.quantity
                    )}
                  </td>
                  {admin && <td>{item.unitPrice?.toFixed(2)}</td>}
                  {admin && <td>{item.amount?.toFixed(2)}</td>}
                  <td>
                    {item.performerName}{' '}
                    {treating && (
                      <button
                        type="button"
                        className="button--danger"
                        aria-label={`Remove ${item.name}`}
                        onClick={() => {
                          if (window.confirm(`Remove ${item.name}?`))
                            void run(send('DELETE', `${url}/items/${item.id}`))
                        }}
                      >
                        Remove
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {appointment.items.length === 0 && <p className="muted">No items yet.</p>}
        {admin && <p className="total">Total: {appointment.total?.toFixed(2)}</p>}
        {['Booking', 'CheckIn', 'Ready'].includes(appointment.status) && (
          <p className="muted">Items are added while the visit is InProgress or OnHold.</p>
        )}
        {treating && (
          <form className="form-inline divided" aria-label="Add item" onSubmit={addItem}>
            <label>
              Item
              <select required value={choice} onChange={(e) => setChoice(e.target.value)}>
                <option value="">Choose</option>
                {services?.map((s) => (
                  <option key={`s${s.id}`} value={`serviceId:${s.id}`}>
                    {s.name}
                    {s.isVaccination && ' (vaccination)'}
                  </option>
                ))}
                {medications?.map((m) => (
                  <option key={`m${m.id}`} value={`medicationId:${m.id}`}>
                    {m.name}
                  </option>
                ))}
              </select>
            </label>
            <label>
              Quantity
              <input
                type="number"
                required
                min="0.001"
                step="0.001"
                value={quantity}
                onChange={(e) => setQuantity(e.target.value)}
              />
            </label>
            {admin && <Performer value={performerId} onChange={setPerformerId} onSessionEnded={onSessionEnded} />}
            <button type="submit">Add item</button>
          </form>
        )}
      </section>
      <section className="card">
        <h3>Prescriptions</h3>
        {appointment.prescriptions.length === 0 && <p className="muted">No prescriptions.</p>}
        {!prescribing && !['Closed', 'Cancelled'].includes(appointment.status) && (
          <p className="muted">The assigned veterinarian prescribes from check-in until the visit is closed.</p>
        )}
        <ul className="list">
          {appointment.prescriptions.map((p) => (
            <li key={p.id}>
              <span>
                {p.medicationName}: {p.dosage}, {p.frequency}, {p.durationDays} days
              </span>
              {prescribing && (
                <span className="actions">
                  <button
                    type="button"
                    aria-label={`Edit ${p.medicationName} prescription`}
                    onClick={() => {
                      setEditing(p.id)
                      setDrug({
                        medicationId: String(p.medicationId),
                        dosage: p.dosage,
                        frequency: p.frequency,
                        durationDays: String(p.durationDays),
                      })
                    }}
                  >
                    Edit
                  </button>
                  <button
                    type="button"
                    className="button--danger"
                    aria-label={`Remove ${p.medicationName} prescription`}
                    onClick={() => {
                      if (window.confirm(`Remove the ${p.medicationName} prescription?`))
                        void run(send('DELETE', `${url}/prescriptions/${p.id}`))
                    }}
                  >
                    Remove
                  </button>
                </span>
              )}
            </li>
          ))}
        </ul>
        {prescribing && (
          <form className="divided" aria-label="Prescribe" onSubmit={prescribe}>
            <div className="form-grid">
              <label>
                Drug
                <select
                  required
                  value={drug.medicationId}
                  onChange={(e) => setDrug({ ...drug, medicationId: e.target.value })}
                >
                  <option value="">Choose</option>
                  {drugs?.map((m) => (
                    <option key={m.id} value={m.id}>
                      {m.name}
                      {!m.isActive && ' (deactivated)'}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Dosage
                <input
                  required
                  maxLength={200}
                  value={drug.dosage}
                  onChange={(e) => setDrug({ ...drug, dosage: e.target.value })}
                />
              </label>
              <label>
                Frequency
                <input
                  required
                  maxLength={200}
                  value={drug.frequency}
                  onChange={(e) => setDrug({ ...drug, frequency: e.target.value })}
                />
              </label>
              <label>
                Course (days)
                <input
                  type="number"
                  required
                  min="1"
                  max="3650"
                  value={drug.durationDays}
                  onChange={(e) => setDrug({ ...drug, durationDays: e.target.value })}
                />
              </label>
            </div>
            <div className="actions">
              <button type="submit">{editing ? 'Save prescription' : 'Prescribe'}</button>
              {editing && (
                <button type="button" onClick={stopEditing}>
                  Cancel edit
                </button>
              )}
            </div>
          </form>
        )}
      </section>
    </>
  )
}

export default ItemsSection
