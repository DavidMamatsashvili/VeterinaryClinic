import { toResult } from './api'
import { getAppointment, when, type Appointment } from './appointments'
import type { Role } from './auth'
import AttachmentsSection from './AttachmentsSection'
import BookingSection from './BookingSection'
import ClinicalSection from './ClinicalSection'
import Errors from './Errors'
import ItemsSection from './ItemsSection'
import PaymentsSection from './PaymentsSection'
import StatusSection from './StatusSection'
import { useLoaded } from './useLoaded'
import type { SectionProps } from './visit'
import Icon from './Icon'
import PageHeader from './PageHeader'

type Props = { id: number; role: Role; onSessionEnded: () => void }

function AppointmentPage({ id, role, onSessionEnded }: Props) {
  const {
    data: appointment,
    setData,
    errors,
    setErrors,
  } = useLoaded(() => getAppointment(id), String(id), onSessionEnded)

  async function run(request: Promise<Response>) {
    setErrors([])
    const result = await toResult<Appointment>(request)
    if (result.status === 'ok') setData(result.data)
    else if (result.status === 'signedOut') onSessionEnded()
    else setErrors(result.messages)
    return result.status === 'ok'
  }

  if (!appointment) return <Errors messages={errors} />
  const section: SectionProps = { appointment, role, run, onSessionEnded }
  const admin = role === 'Administrator'
  // Mirrors the server: before treatment any doctor can be assigned, during it only an unavailable one replaced.
  const beforeTreatment = ['Booking', 'CheckIn'].includes(appointment.status)
  const needsDoctor = ['InProgress', 'OnHold', 'Ready'].includes(appointment.status) && !appointment.doctorAvailable

  return (
    <section className="page">
      <PageHeader title="Appointment" back={{ href: '#/appointments', label: 'Back to appointments' }}>
        {admin && ['Ready', 'Paid', 'Closed'].includes(appointment.status) && (
          <a className="button" href={`#/appointments/${appointment.id}/invoice`}>
            <Icon name="invoice" />
            Invoice
          </a>
        )}
      </PageHeader>
      <div className="card">
        <p>
          {when(appointment.startsAt)}, <a href={`#/pets/${appointment.petId}`}>{appointment.petName}</a>, owner{' '}
          {admin ? <a href={`#/owners/${appointment.ownerId}`}>{appointment.ownerName}</a> : appointment.ownerName}
        </p>
        <div className="facts">
          <p className="badge-line" data-status={appointment.status}>
            Status: {appointment.status}
          </p>
          <p>Doctor: {appointment.doctorName ?? 'Not assigned'}</p>
          <p>Administrator: {appointment.administratorName}</p>
        </div>
        {appointment.cancellationReason && <p>Cancelled: {appointment.cancellationReason}</p>}
      </div>
      <Errors messages={errors} />
      {/* Remounted on a status change, so that each form starts from the stored values. */}
      <StatusSection key={`s${appointment.status}`} {...section} />
      {(needsDoctor || (beforeTreatment && !appointment.doctorAvailable)) && (
        <p role="alert">The assigned doctor can no longer treat. Assign another.</p>
      )}
      {admin && (beforeTreatment || needsDoctor) && (
        <BookingSection key={`b${appointment.status}`} {...section} />
      )}
      <ClinicalSection key={`c${appointment.status}`} {...section} />
      <ItemsSection {...section} />
      <PaymentsSection {...section} />
      <AttachmentsSection {...section} />
    </section>
  )
}

export default AppointmentPage
