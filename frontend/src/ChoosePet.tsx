import { useState, type SubmitEvent } from 'react'
import { toResult } from './api'
import Errors from './Errors'
import Icon from './Icon'
import PageHeader from './PageHeader'

type PetMatch = { id: number; name: string; chipNumber: string | null; ownerName: string }

/** The first step of booking from the appointment list: which pet the visit is for. */
function ChoosePet({ onSessionEnded }: { onSessionEnded: () => void }) {
  const [term, setTerm] = useState('')
  const [pets, setPets] = useState<PetMatch[]>()
  const [errors, setErrors] = useState<string[]>([])

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    const result = await toResult<{ pets: PetMatch[] }>(fetch(`/api/search?q=${encodeURIComponent(term)}`))
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else {
      setErrors([])
      setPets(result.data.pets)
    }
  }

  return (
    <section className="page narrow">
      <PageHeader title="Book appointment" back={{ href: '#/appointments', label: 'Back to appointments' }} />
      <form className="card form-inline search" onSubmit={(event) => void submit(event)}>
        <label>
          Pet name or chip number
          <input type="search" required maxLength={200} value={term} onChange={(e) => setTerm(e.target.value)} />
        </label>
        <button type="submit">
          <Icon name="search" />
          Find pet
        </button>
      </form>
      <Errors messages={errors} />
      {pets?.length === 0 && (
        <p className="empty">
          No pet found. Register it on its <a href="#/owners">owner's page</a> first.
        </p>
      )}
      {pets && pets.length > 0 && (
        <div className="card">
          <h3>Pets</h3>
          <ul className="list">
            {pets.map((pet) => (
              <li key={pet.id}>
                <a href={`#/pets/${pet.id}/book`}>{pet.name}</a>
                <span>{pet.chipNumber}</span>
                <span className="muted">(owner: {pet.ownerName})</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  )
}

export default ChoosePet
