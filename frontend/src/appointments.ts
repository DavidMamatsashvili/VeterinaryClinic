import { send, toResult } from './api'

export type Status = 'Booking' | 'CheckIn' | 'InProgress' | 'OnHold' | 'Ready' | 'Paid' | 'Closed' | 'Cancelled'

export const statuses: readonly Status[] = ['Booking', 'CheckIn', 'InProgress', 'OnHold', 'Ready', 'Paid', 'Closed', 'Cancelled']

export type Appointment = {
  id: number
  startsAt: string
  status: Status
  complaint: string
  petId: number
  petName: string
  ownerId: number
  ownerName: string
  administratorName: string
  doctorId: number | null
  doctorName: string | null
  anamnesis: string | null
  diagnosis: string | null
  examinationNotes: string | null
  cancellationReason: string | null
  hasStarted: boolean
  items: LineItem[]
  prescriptions: Prescription[]
  payments: Payment[]
  attachments: { id: number; fileName: string }[]
  correctionNotes: { id: number; text: string; recordedBy: string; at: string }[]
  durationMinutes: number
  doctorAvailable: boolean
  assignedToViewer: boolean
  // Money is null for veterinarians, who are not given any.
  total: number | null
  paid: number | null
  balance: number | null
}

export type Payment = {
  id: number
  amount: number
  paidOn: string
  reversesPaymentId: number | null
  reason: string | null
  recordedBy: string | null
}

export type LineItem = {
  id: number
  name: string
  quantity: number
  unitPrice: number | null
  amount: number | null
  performerName: string
}

export type Prescription = {
  id: number
  medicationId: number
  medicationName: string
  dosage: string
  frequency: string
  durationDays: number
}

export type Doctor = { id: number; fullName: string }

export const when = (value: string) => value.slice(0, 16).replace('T', ' ')

export const listAppointments = (query: string) => toResult<Appointment[]>(fetch(`/api/appointments${query}`))

export const getAppointment = (id: number) => toResult<Appointment>(fetch(`/api/appointments/${id}`))

export const listDoctors = () => toResult<Doctor[]>(fetch('/api/employees/doctors'))

export const bookAppointment = (body: unknown) => toResult<Appointment>(send('POST', '/api/appointments', body))
