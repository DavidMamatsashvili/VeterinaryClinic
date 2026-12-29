import { send, toResult } from './api'
import type { Role } from './auth'

export type Employee = {
  id: number
  fullName: string
  role: Role
  specialization: string | null
  rating: number | null
  isActive: boolean
  userName: string | null
}

export type EmployeeInput = Pick<Employee, 'fullName' | 'role' | 'specialization' | 'rating'>

export type AccountInput = { userName: string; password: string }

export const listEmployees = (signal: AbortSignal) => toResult<Employee[]>(fetch('/api/employees', { signal }))

export const getEmployee = (id: number, signal: AbortSignal) =>
  toResult<Employee>(fetch(`/api/employees/${id}`, { signal }))

export const createEmployee = (employee: EmployeeInput, account: AccountInput | null) =>
  toResult<Employee>(send('POST', '/api/employees', { ...employee, account }))

export const updateEmployee = (id: number, employee: EmployeeInput) =>
  toResult<Employee>(send('PUT', `/api/employees/${id}`, employee))

export const setEmployeeActive = (id: number, isActive: boolean) =>
  toResult<Employee>(send('POST', `/api/employees/${id}/${isActive ? 'activate' : 'deactivate'}`))

export const createAccount = (id: number, account: AccountInput) =>
  toResult<Employee>(send('POST', `/api/employees/${id}/account`, account))

export const resetPassword = (id: number, password: string) =>
  toResult<void>(send('PUT', `/api/employees/${id}/account/password`, { password }))
