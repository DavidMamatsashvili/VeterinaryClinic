import { useEffect, useState, type SubmitEvent } from 'react'
import type { Result } from './api'
import Errors from './Errors'
import { emptyFields, toFields, toInput } from './ownerForm'
import OwnerFields from './OwnerFields'
import History from './History'
import OwnerPets from './OwnerPets'
import { archiveOwner, getOwner, restoreOwner, updateOwner, type Owner } from './owners'
import PageHeader from './PageHeader'

/** The owner card. An archived owner can be read and restored, not changed. */
function OwnerPage({ id, onSessionEnded }: { id: number; onSessionEnded: () => void }) {
  const [owner, setOwner] = useState<Owner>()
  const [fields, setFields] = useState(emptyFields)
  const [errors, setErrors] = useState<string[]>([])
  const [message, setMessage] = useState<string>()
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    const controller = new AbortController()

    void getOwner(id, controller.signal).then((result) => {
      if (controller.signal.aborted) return
      if (result.status === 'signedOut') onSessionEnded()
      else if (result.status === 'refused') setErrors(result.messages)
      else {
        setOwner(result.data)
        setFields(toFields(result.data))
      }
    })

    return () => controller.abort()
  }, [id, onSessionEnded])

  async function change(request: () => Promise<Result<Owner>>, done: string) {
    setErrors([])
    setMessage(undefined)
    setSubmitting(true)

    const result = await request()

    setSubmitting(false)
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else {
      setOwner(result.data)
      setFields(toFields(result.data))
      setMessage(done)
    }
  }

  function save(event: SubmitEvent) {
    event.preventDefault()
    void change(() => updateOwner(id, toInput(fields)), 'Saved.')
  }

  const archivedAt = owner?.archivedAt

  return (
    <section className="page">
      <PageHeader title="Owner" back={{ href: '#/owners', label: 'Back to owners' }} />
      <Errors messages={errors} />
      {!owner && errors.length === 0 && <p className="loading">Loading...</p>}
      {owner && (
        <>
          <div className="card">
            <p className="badge-line" data-status={archivedAt ? 'Archived' : 'Active'}>
              Status: {archivedAt ? `Archived on ${new Date(archivedAt).toLocaleDateString()}` : 'Active'}
            </p>
            <form aria-label="Owner details" onSubmit={save}>
              <fieldset disabled={!!archivedAt}>
                <OwnerFields value={fields} onChange={setFields} />
                {!archivedAt && (
                  <button type="submit" disabled={submitting}>
                    Save
                  </button>
                )}
              </fieldset>
            </form>
            {message && <p role="status">{message}</p>}
            <div className="actions divided">
              <button
                type="button"
                className={archivedAt ? undefined : 'button--danger'}
                disabled={submitting}
                onClick={() =>
                  void (archivedAt
                    ? change(() => restoreOwner(id), 'The owner was restored.')
                    : change(() => archiveOwner(id), 'The owner was archived.'))
                }
              >
                {archivedAt ? 'Restore' : 'Archive'}
              </button>
            </div>
          </div>
          <OwnerPets owner={owner} onSessionEnded={onSessionEnded} />
          <History url={`/api/owners/${owner.id}/history`} onSessionEnded={onSessionEnded} />
        </>
      )}
    </section>
  )
}

export default OwnerPage
