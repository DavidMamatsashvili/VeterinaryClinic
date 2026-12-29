import { useState, type SubmitEvent } from 'react'
import Errors from './Errors'
import PetFields from './PetFields'
import { emptyFields, toInput } from './petForm'
import { registerPet } from './pets'
import PageHeader from './PageHeader'

function NewPet({ ownerId, onSessionEnded }: { ownerId: number; onSessionEnded: () => void }) {
  const [fields, setFields] = useState(emptyFields)
  const [errors, setErrors] = useState<string[]>([])
  const [submitting, setSubmitting] = useState(false)

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    setErrors([])
    setSubmitting(true)

    const result = await registerPet(ownerId, toInput(fields))

    if (result.status === 'ok') {
      window.location.hash = `#/pets/${result.data.id}`
      return
    }

    setSubmitting(false)
    if (result.status === 'signedOut') onSessionEnded()
    else setErrors(result.messages)
  }

  return (
    <section className="page narrow">
      <PageHeader title="Register pet" back={{ href: `#/owners/${ownerId}`, label: 'Back to the owner' }} />
      <form className="card" onSubmit={(event) => void submit(event)}>
        <PetFields value={fields} onChange={setFields} />
        <Errors messages={errors} />
        <button type="submit" disabled={submitting}>
          Register pet
        </button>
      </form>
    </section>
  )
}

export default NewPet
