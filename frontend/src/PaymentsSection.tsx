import { useState, type SubmitEvent } from 'react'
import { send } from './api'
import { when, type Payment } from './appointments'
import type { SectionProps } from './visit'

function Reversal({ payment, url, run }: { payment: Payment; url: string; run: SectionProps['run'] }) {
  const [reason, setReason] = useState('')

  return (
    <form
      className="form-inline"
      aria-label={`Reverse payment of ${payment.amount.toFixed(2)}`}
      onSubmit={(event) => {
        event.preventDefault()
        if (window.confirm(`Reverse the payment of ${payment.amount.toFixed(2)}?`))
          void run(send('POST', `${url}/payments/${payment.id}/reversal`, { reason }))
      }}
    >
      <label>
        Reason for reversal
        <input required maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
      </label>
      <button type="submit" className="button--danger">
        Reverse
      </button>
    </form>
  )
}

/** Money, for administrators only. Payments are never edited: a wrong one is reversed. */
function PaymentsSection({ appointment, role, run }: SectionProps) {
  const [amount, setAmount] = useState('')
  const [note, setNote] = useState('')
  const url = `/api/appointments/${appointment.id}`

  if (role !== 'Administrator') return null

  const reversed = new Set(appointment.payments.map((p) => p.reversesPaymentId))

  function pay(event: SubmitEvent) {
    event.preventDefault()
    if (!window.confirm(`Record a payment of ${Number(amount).toFixed(2)}?`)) return
    void run(send('POST', `${url}/payments`, { amount: Number(amount) })).then((ok) => ok && setAmount(''))
  }

  return (
    <section className="card">
      <h3>Payments</h3>
      <p>Appointment total: {appointment.total?.toFixed(2)}</p>
      <p>Amount paid: {appointment.paid?.toFixed(2)}</p>
      <p className="total">Balance: {appointment.balance?.toFixed(2)}</p>
      {['Booking', 'CheckIn', 'InProgress', 'OnHold'].includes(appointment.status) && (
        <p className="muted">Payments are recorded when the appointment is Ready.</p>
      )}
      {appointment.payments.length === 0 && <p className="muted">No payments recorded.</p>}
      <ul className="list">
        {appointment.payments.map((p) => (
          <li key={p.id}>
            <span>
              {p.paidOn}: {p.amount.toFixed(2)}
              {p.reversesPaymentId && ` (reversal: ${p.reason})`}
              {p.recordedBy && `, by ${p.recordedBy}`}
            </span>
            {appointment.status === 'Ready' && !p.reversesPaymentId && !reversed.has(p.id) && (
              <Reversal payment={p} url={url} run={run} />
            )}
          </li>
        ))}
      </ul>
      {appointment.status === 'Ready' && (appointment.balance ?? 0) > 0 && (
        <form className="form-inline divided" aria-label="Payment" onSubmit={pay}>
          <label>
            Amount
            <input
              type="number"
              required
              min="0.01"
              step="0.01"
              value={amount}
              onChange={(e) => setAmount(e.target.value)}
            />
          </label>
          <button type="submit">Record payment</button>
        </form>
      )}
      {appointment.correctionNotes.length > 0 && <h4>Correction notes</h4>}
      <ul className="list">
        {appointment.correctionNotes.map((n) => (
          <li key={n.id}>
            {when(n.at)}, {n.recordedBy}: {n.text}
          </li>
        ))}
      </ul>
      {appointment.status === 'Closed' && (
        <form
          className="divided"
          aria-label="Correction note"
          onSubmit={(event) => {
            event.preventDefault()
            void run(send('POST', `${url}/correction-notes`, { text: note })).then((ok) => ok && setNote(''))
          }}
        >
          <label>
            Correction note
            <textarea required maxLength={2000} value={note} onChange={(e) => setNote(e.target.value)} />
          </label>
          <button type="submit">Add note</button>
        </form>
      )}
    </section>
  )
}

export default PaymentsSection
