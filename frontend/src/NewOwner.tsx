import { useState, type SubmitEvent } from 'react'
import Errors from './Errors'
import { emptyFields, toInput } from './ownerForm'
import OwnerFields from './OwnerFields'
import { createOwner } from './owners'
import PageHeader from './PageHeader'

function NewOwner({ onSessionEnded }: { onSessionEnded: () => void }) {
  const [fields, setFields] = useState(emptyFields)
  const [errors, setErrors] = useState<string[]>([])
  const [submitting, setSubmitting] = useState(false)

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    setErrors([])
    setSubmitting(true)

    const result = await createOwner(toInput(fields))

    if (result.status === 'ok') {
      window.location.hash = `#/owners/${result.data.id}`
      return
    }

    setSubmitting(false)
    if (result.status === 'signedOut') onSessionEnded()
    else setErrors(result.messages)
  }

  return (
    <section className="page narrow">
      <PageHeader title="New owner" back={{ href: '#/owners', label: 'Back to owners' }} />
      <form className="card" onSubmit={(event) => void submit(event)}>
        <OwnerFields value={fields} onChange={setFields} />
        <Errors messages={errors} />
        <button type="submit" disabled={submitting}>
          Create owner
        </button>
      </form>
    </section>
  )
}

export default NewOwner
