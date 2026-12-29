import type { Owner, OwnerInput } from './owners'

/** The owner form as typed; a blank email is sent as none. */
export type Fields = { fullName: string; phone: string; email: string }

export const emptyFields: Fields = { fullName: '', phone: '', email: '' }

export const toFields = (owner: Owner): Fields => ({
  fullName: owner.fullName,
  phone: owner.phone,
  email: owner.email ?? '',
})

export const toInput = (fields: Fields): OwnerInput => ({
  fullName: fields.fullName,
  phone: fields.phone,
  email: fields.email.trim() || null,
})
