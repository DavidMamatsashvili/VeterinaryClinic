import type { Pet, PetInput, Sex, Species } from './pets'

/** The pet form as typed; blank optional fields are sent as none. */
export type Fields = {
  name: string
  species: Species
  sex: Sex
  breed: string
  dateOfBirth: string
  coloring: string
  chipNumber: string
}

export const emptyFields: Fields = {
  name: '',
  species: 'Dog',
  sex: 'Unknown',
  breed: '',
  dateOfBirth: '',
  coloring: '',
  chipNumber: '',
}

export const toFields = (pet: Pet): Fields => ({
  name: pet.name,
  species: pet.species,
  sex: pet.sex,
  breed: pet.breed ?? '',
  dateOfBirth: pet.dateOfBirth ?? '',
  coloring: pet.coloring ?? '',
  chipNumber: pet.chipNumber ?? '',
})

export const toInput = (fields: Fields): PetInput => ({
  name: fields.name,
  species: fields.species,
  sex: fields.sex,
  breed: fields.breed.trim() || null,
  dateOfBirth: fields.dateOfBirth || null,
  coloring: fields.coloring.trim() || null,
  chipNumber: fields.chipNumber.trim() || null,
})

/** Today where the user is, as a date input writes it. */
export function today(): string {
  const now = new Date()
  const two = (part: number) => String(part).padStart(2, '0')
  return `${now.getFullYear()}-${two(now.getMonth() + 1)}-${two(now.getDate())}`
}
