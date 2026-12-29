import { toResult } from './api'
import { when, type Appointment } from './appointments'
import Errors from './Errors'
import { useLoaded } from './useLoaded'
import Icon from './Icon'
import PageHeader from './PageHeader'

function Invoice({ id, onSessionEnded }: { id: number; onSessionEnded: () => void }) {
  const { data, errors } = useLoaded(
    () => toResult<Appointment>(fetch(`/api/appointments/${id}/invoice`)),
    String(id),
    onSessionEnded,
  )

  if (!data) return <Errors messages={errors} />

  return (
    <section className="page narrow">
      <PageHeader
        title={`Invoice for appointment ${data.id}`}
        back={{ href: `#/appointments/${data.id}`, label: 'Back to the appointment' }}
      >
        <button type="button" className="button--primary" onClick={() => window.print()}>
          <Icon name="print" />
          Print
        </button>
      </PageHeader>
      <div className="card">
        <p>
          {when(data.startsAt)}. Owner: {data.ownerName}. Pet: {data.petName}.
        </p>
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>Item</th>
                <th>Quantity</th>
                <th>Price</th>
                <th>Amount</th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((item) => (
                <tr key={item.id}>
                  <td>{item.name}</td>
                  <td>{item.quantity}</td>
                  <td>{item.unitPrice?.toFixed(2)}</td>
                  <td>{item.amount?.toFixed(2)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <p className="total">Total: {data.total?.toFixed(2)}</p>
        <ul className="list">
          {data.payments.map((p) => (
            <li key={p.id}>
              {p.reversesPaymentId ? 'Reversed' : 'Paid'} {p.paidOn}: {p.amount.toFixed(2)}
            </li>
          ))}
        </ul>
        <p className="total">Balance: {data.balance?.toFixed(2)}</p>
        {data.correctionNotes.map((n) => (
          <p key={n.id}>Correction: {n.text}</p>
        ))}
      </div>
    </section>
  )
}

export default Invoice
