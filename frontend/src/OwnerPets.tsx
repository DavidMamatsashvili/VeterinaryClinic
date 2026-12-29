import { useEffect, useState } from 'react'
import Errors from './Errors'
import type { Owner } from './owners'
import { listPets, type Pet } from './pets'
import Icon from './Icon'

type Props = { owner: Owner; onSessionEnded: () => void }

/** The pets on an owner card. They stay listed when the owner is archived. */
function OwnerPets({ owner, onSessionEnded }: Props) {
  const [archived, setArchived] = useState(false)
  // Kept with the choice it answers, so that one list is never shown under the other.
  const [loaded, setLoaded] = useState<{ archived: boolean; pets: Pet[] }>()
  const [errors, setErrors] = useState<string[]>([])

  useEffect(() => {
    const controller = new AbortController()

    void listPets(owner.id, archived, controller.signal).then((result) => {
      if (controller.signal.aborted) return
      if (result.status === 'signedOut') onSessionEnded()
      else if (result.status === 'refused') setErrors(result.messages)
      else {
        setErrors([])
        setLoaded({ archived, pets: result.data })
      }
    })

    return () => controller.abort()
  }, [owner.id, archived, onSessionEnded])

  const pets = loaded?.archived === archived ? loaded.pets : undefined

  return (
    <section className="card">
      <div className="card-header">
        <h3>Pets</h3>
        {!owner.archivedAt && (
          <a className="button button--primary" href={`#/owners/${owner.id}/new-pet`}>
            <Icon name="plus" />
            Register pet
          </a>
        )}
      </div>
      <label className="inline">
        <input type="checkbox" checked={archived} onChange={(event) => setArchived(event.target.checked)} />
        Show archived pets
      </label>
      <Errors messages={errors} />
      {!pets && errors.length === 0 && <p className="loading">Loading pets...</p>}
      {pets?.length === 0 && <p className="empty">{archived ? 'No archived pets.' : 'No pets.'}</p>}
      {pets && pets.length > 0 && (
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>Name</th>
                <th>Species</th>
                <th>Sex</th>
                <th>Breed</th>
                <th>Weight (kg)</th>
              </tr>
            </thead>
            <tbody>
              {pets.map((pet) => (
                <tr key={pet.id}>
                  <td>
                    <a href={`#/pets/${pet.id}`}>{pet.name}</a>
                  </td>
                  <td>{pet.species}</td>
                  <td>{pet.sex}</td>
                  <td>{pet.breed}</td>
                  <td>{pet.currentWeight?.kilograms}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

export default OwnerPets
