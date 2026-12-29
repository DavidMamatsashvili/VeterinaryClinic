import { useEffect, useState, type SubmitEvent } from 'react'
import Errors from './Errors'
import { listOwners, type Owner } from './owners'
import { transferPet, type Pet } from './pets'

type Props = { pet: Pet; onTransferred: (pet: Pet) => void; onSessionEnded: () => void }

/** Moving a pet to another owner is its own action, never part of editing the pet. */
function TransferSection({ pet, onTransferred, onSessionEnded }: Props) {
  const [owners, setOwners] = useState<Owner[]>([])
  const [chosen, setChosen] = useState('')
  const [errors, setErrors] = useState<string[]>([])
  const [message, setMessage] = useState<string>()
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    const controller = new AbortController()

    void listOwners(false, controller.signal).then((result) => {
      if (controller.signal.aborted) return
      if (result.status === 'signedOut') onSessionEnded()
      else if (result.status === 'refused') setErrors(result.messages)
      else setOwners(result.data)
    })

    return () => controller.abort()
  }, [onSessionEnded])

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    setErrors([])
    setMessage(undefined)
    setSubmitting(true)

    const result = await transferPet(pet.id, Number(chosen))

    setSubmitting(false)
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else {
      setChosen('')
      setMessage(`${result.data.name} now belongs to ${result.data.owner.fullName}.`)
      onTransferred(result.data)
    }
  }

  return (
    <section className="card">
      <h3>Transfer to another owner</h3>
      <form className="form-inline" aria-label="Transfer" onSubmit={(event) => void submit(event)}>
        <label>
          New owner
          <select required value={chosen} onChange={(event) => setChosen(event.target.value)}>
            <option value="">Choose an owner</option>
            {owners
              .filter((owner) => owner.id !== pet.owner.id)
              .map((owner) => (
                <option key={owner.id} value={owner.id}>
                  {owner.fullName} ({owner.phone})
                </option>
              ))}
          </select>
        </label>
        <Errors messages={errors} />
        {message && <p role="status">{message}</p>}
        <button type="submit" disabled={submitting}>
          Transfer
        </button>
      </form>
    </section>
  )
}

export default TransferSection
