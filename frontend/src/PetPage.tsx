import { useEffect, useState, type SubmitEvent } from 'react'
import type { Result } from './api'
import type { Role } from './auth'
import History from './History'
import PetRecords from './PetRecords'
import Errors from './Errors'
import PetFields from './PetFields'
import { emptyFields, toFields, toInput } from './petForm'
import { archivePet, getPet, restorePet, updatePet, type Pet } from './pets'
import TransferSection from './TransferSection'
import WeightSection from './WeightSection'
import Icon from './Icon'
import PageHeader from './PageHeader'

/** The pet card. An archived pet can be read and restored, not changed. */
function PetPage({ id, role, onSessionEnded }: { id: number; role: Role; onSessionEnded: () => void }) {
  // Veterinarians read the card of their patients.
  const admin = role === 'Administrator'
  const [pet, setPet] = useState<Pet>()
  const [fields, setFields] = useState(emptyFields)
  const [errors, setErrors] = useState<string[]>([])
  const [message, setMessage] = useState<string>()
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    const controller = new AbortController()

    void getPet(id, controller.signal).then((result) => {
      if (controller.signal.aborted) return
      if (result.status === 'signedOut') onSessionEnded()
      else if (result.status === 'refused') setErrors(result.messages)
      else {
        setPet(result.data)
        setFields(toFields(result.data))
      }
    })

    return () => controller.abort()
  }, [id, onSessionEnded])

  async function change(request: () => Promise<Result<Pet>>, done: string) {
    setErrors([])
    setMessage(undefined)
    setSubmitting(true)

    const result = await request()

    setSubmitting(false)
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else {
      setPet(result.data)
      setFields(toFields(result.data))
      setMessage(done)
    }
  }

  function save(event: SubmitEvent) {
    event.preventDefault()
    void change(() => updatePet(id, toInput(fields)), 'Saved.')
  }

  const archivedAt = pet?.archivedAt

  return (
    <section className="page">
      <PageHeader title="Pet">
        {pet && admin && !archivedAt && !pet.owner.isArchived && (
          <a className="button button--primary" href={`#/pets/${pet.id}/book`}>
            <Icon name="calendar" />
            Book appointment
          </a>
        )}
      </PageHeader>
      <Errors messages={errors} />
      {!pet && errors.length === 0 && <p className="loading">Loading...</p>}
      {pet && (
        <>
          <div className="card">
            <div className="facts">
              <p>
                Owner: {admin ? <a href={`#/owners/${pet.owner.id}`}>{pet.owner.fullName}</a> : pet.owner.fullName}
                {pet.owner.isArchived && ' (archived)'}
              </p>
              <p className="badge-line" data-status={archivedAt ? 'Archived' : 'Active'}>
                Status: {archivedAt ? `Archived on ${new Date(archivedAt).toLocaleDateString()}` : 'Active'}
              </p>
            </div>
            <form aria-label="Pet details" onSubmit={save}>
              <fieldset disabled={!!archivedAt || !admin}>
                <PetFields value={fields} onChange={setFields} />
                {!archivedAt && admin && (
                  <button type="submit" disabled={submitting}>
                    Save
                  </button>
                )}
              </fieldset>
            </form>
            {message && <p role="status">{message}</p>}
            {admin && (
              <div className="actions divided">
                <button
                  type="button"
                  className={archivedAt ? undefined : 'button--danger'}
                  hidden={!admin}
                  disabled={submitting}
                  onClick={() =>
                    void (archivedAt
                      ? change(() => restorePet(id), 'The pet was restored.')
                      : change(() => archivePet(id), 'The pet was archived.'))
                  }
                >
                  {archivedAt ? 'Restore' : 'Archive'}
                </button>
              </div>
            )}
          </div>
          <WeightSection petId={pet.id} readOnly={!!archivedAt || !admin} onSessionEnded={onSessionEnded} />
          <PetRecords petId={pet.id} canUpload={admin && !archivedAt} onSessionEnded={onSessionEnded} />
          <History url={`/api/pets/${pet.id}/history`} onSessionEnded={onSessionEnded} />
          {/* Only the owner changes, so whatever is being typed in the form is kept. */}
          {!archivedAt && admin && <TransferSection pet={pet} onTransferred={setPet} onSessionEnded={onSessionEnded} />}
        </>
      )}
    </section>
  )
}

export default PetPage
