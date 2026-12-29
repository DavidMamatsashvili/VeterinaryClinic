import { useEffect, useState } from 'react'
import Errors from './Errors'
import { listOwners, type Owner } from './owners'
import Icon from './Icon'
import PageHeader from './PageHeader'

function OwnerList({ onSessionEnded }: { onSessionEnded: () => void }) {
  const [archived, setArchived] = useState(false)
  // Kept with the choice it answers, so that one list is never shown under the other.
  const [loaded, setLoaded] = useState<{ archived: boolean; owners: Owner[] }>()
  const [errors, setErrors] = useState<string[]>([])

  useEffect(() => {
    const controller = new AbortController()

    void listOwners(archived, controller.signal).then((result) => {
      if (controller.signal.aborted) return
      if (result.status === 'signedOut') onSessionEnded()
      else if (result.status === 'refused') setErrors(result.messages)
      else {
        setErrors([])
        setLoaded({ archived, owners: result.data })
      }
    })

    return () => controller.abort()
  }, [archived, onSessionEnded])

  const owners = loaded?.archived === archived ? loaded.owners : undefined

  return (
    <section className="page">
      <PageHeader title="Owners">
        <a className="button button--primary" href="#/owners/new">
          <Icon name="plus" />
          New owner
        </a>
      </PageHeader>
      <label className="inline">
        <input type="checkbox" checked={archived} onChange={(event) => setArchived(event.target.checked)} />
        Show archived owners
      </label>
      <Errors messages={errors} />
      {!owners && errors.length === 0 && <p className="loading">Loading...</p>}
      {owners?.length === 0 && <p className="empty">{archived ? 'No archived owners.' : 'No owners.'}</p>}
      {owners && owners.length > 0 && (
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>Name</th>
                <th>Phone</th>
                <th>Email</th>
              </tr>
            </thead>
            <tbody>
              {owners.map((owner) => (
                <tr key={owner.id}>
                  <td>
                    <a href={`#/owners/${owner.id}`}>{owner.fullName}</a>
                  </td>
                  <td>{owner.phone}</td>
                  <td>{owner.email}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

export default OwnerList
