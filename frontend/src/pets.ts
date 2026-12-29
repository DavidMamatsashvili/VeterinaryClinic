import { send, toResult } from './api'

export type Species = 'Dog' | 'Cat' | 'Other'

export type Sex = 'Female' | 'Male' | 'Unknown'

export type WeightEntry = { id: number; measuredOn: string; kilograms: number }

export type Pet = {
  id: number
  name: string
  species: Species
  sex: Sex
  breed: string | null
  dateOfBirth: string | null
  coloring: string | null
  chipNumber: string | null
  archivedAt: string | null
  owner: { id: number; fullName: string; isArchived: boolean }
  currentWeight: WeightEntry | null
}

export type PetInput = Pick<Pet, 'name' | 'species' | 'sex' | 'breed' | 'dateOfBirth' | 'coloring' | 'chipNumber'>

export const listPets = (ownerId: number, archived: boolean, signal: AbortSignal) =>
  toResult<Pet[]>(fetch(`/api/owners/${ownerId}/pets?archived=${archived}`, { signal }))

export const getPet = (id: number, signal: AbortSignal) => toResult<Pet>(fetch(`/api/pets/${id}`, { signal }))

export const registerPet = (ownerId: number, pet: PetInput) =>
  toResult<Pet>(send('POST', '/api/pets', { ownerId, ...pet }))

export const updatePet = (id: number, pet: PetInput) => toResult<Pet>(send('PUT', `/api/pets/${id}`, pet))

export const archivePet = (id: number) => toResult<Pet>(send('DELETE', `/api/pets/${id}`))

export const restorePet = (id: number) => toResult<Pet>(send('POST', `/api/pets/${id}/restore`))

export const transferPet = (id: number, ownerId: number) =>
  toResult<Pet>(send('POST', `/api/pets/${id}/transfer`, { ownerId }))

export const listWeights = (id: number, signal: AbortSignal) =>
  toResult<WeightEntry[]>(fetch(`/api/pets/${id}/weights`, { signal }))

export const addWeight = (id: number, kilograms: number, measuredOn: string) =>
  toResult<void>(send('POST', `/api/pets/${id}/weights`, { kilograms, measuredOn }))
