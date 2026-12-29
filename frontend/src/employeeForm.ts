import type { Role } from './auth'
import type { Employee, EmployeeInput } from './employees'

/** The employee form as typed; the rating stays text until it is sent. */
export type Fields = { fullName: string; role: Role; specialization: string; rating: string }

export const emptyFields: Fields = { fullName: '', role: 'Veterinarian', specialization: '', rating: '' }

export const toFields = (employee: Employee): Fields => ({
  fullName: employee.fullName,
  role: employee.role,
  specialization: employee.specialization ?? '',
  rating: employee.rating === null ? '' : String(employee.rating),
})

export const toInput = (fields: Fields): EmployeeInput => ({
  fullName: fields.fullName,
  role: fields.role,
  specialization: fields.specialization.trim() || null,
  rating: fields.rating === '' ? null : Number(fields.rating),
})
