import { useState, type SubmitEvent } from 'react'
import { toResult } from './api'
import Errors from './Errors'
import type { Owner } from './owners'
import Icon from './Icon'
import PageHeader from './PageHeader'

type PetMatch = { id: number; name: string; chipNumber: string | null; ownerId: number; ownerName: string }
type Results = { owners: Owner[]; pets: PetMatch[] }

function SearchPage({ onSessionEnded }: { onSessionEnded: () => void }) {
  const [term, setTerm] = useState('')
  const [results, setResults] = useState<Results>()
  const [errors, setErrors] = useState<string[]>([])

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    const result = await toResult<Results>(fetch(`/api/search?q=${encodeURIComponent(term)}`))
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else {
      setErrors([])
      setResults(result.data)
    }
  }

  return (
    <section className="page">
      <PageHeader title="Search" />
      <form className="card form-inline search" onSubmit={(event) => void submit(event)}>
        <label>
          Owner name, phone, pet name or chip number
          <input type="search" required maxLength={200} value={term} onChange={(e) => setTerm(e.target.value)} />
        </label>
        <button type="submit">
          <Icon name="search" />
          Search
        </button>
      </form>
      <Errors messages={errors} />
      {results && results.owners.length + results.pets.length === 0 && <p className="empty">Nothing found.</p>}
      {results && results.owners.length > 0 && (
        <div className="card">
          <h3>Owners</h3>
          <ul className="list">
            {results.owners.map((owner) => (
              <li key={owner.id}>
                <a href={`#/owners/${owner.id}`}>{owner.fullName}</a>
                <span className="muted">{owner.phone}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
      {results && results.pets.length > 0 && (
        <div className="card">
          <h3>Pets</h3>
          <ul className="list">
            {results.pets.map((pet) => (
              <li key={pet.id}>
                <a href={`#/pets/${pet.id}`}>{pet.name}</a>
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

export default SearchPage
