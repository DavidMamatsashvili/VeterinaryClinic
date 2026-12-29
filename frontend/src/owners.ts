import { send, toResult } from './api'

export type Owner = {
  id: number
  fullName: string
  phone: string
  email: string | null
  archivedAt: string | null
}

export type OwnerInput = Pick<Owner, 'fullName' | 'phone' | 'email'>

export const listOwners = (archived: boolean, signal: AbortSignal) =>
  toResult<Owner[]>(fetch(`/api/owners?archived=${archived}`, { signal }))

export const getOwner = (id: number, signal: AbortSignal) => toResult<Owner>(fetch(`/api/owners/${id}`, { signal }))

export const createOwner = (owner: OwnerInput) => toResult<Owner>(send('POST', '/api/owners', owner))

export const updateOwner = (id: number, owner: OwnerInput) => toResult<Owner>(send('PUT', `/api/owners/${id}`, owner))

export const archiveOwner = (id: number) => toResult<Owner>(send('DELETE', `/api/owners/${id}`))

export const restoreOwner = (id: number) => toResult<Owner>(send('POST', `/api/owners/${id}/restore`))
