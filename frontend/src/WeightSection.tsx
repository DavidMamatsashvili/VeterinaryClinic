import { useEffect, useState, type SubmitEvent } from 'react'
import Errors from './Errors'
import { today } from './petForm'
import { addWeight, listWeights, type WeightEntry } from './pets'

type Props = { petId: number; readOnly: boolean; onSessionEnded: () => void }

/** The weight history, latest first. Entries are added and never changed. */
function WeightSection({ petId, readOnly, onSessionEnded }: Props) {
  const [weights, setWeights] = useState<WeightEntry[]>()
  const [kilograms, setKilograms] = useState('')
  const [measuredOn, setMeasuredOn] = useState(today)
  const [errors, setErrors] = useState<string[]>([])
  const [submitting, setSubmitting] = useState(false)
  // Counts the additions, to read the history again after each.
  const [added, setAdded] = useState(0)

  useEffect(() => {
    const controller = new AbortController()

    void listWeights(petId, controller.signal).then((result) => {
      if (controller.signal.aborted) return
      if (result.status === 'signedOut') onSessionEnded()
      else if (result.status === 'refused') setErrors(result.messages)
      else setWeights(result.data)
    })

    return () => controller.abort()
  }, [petId, added, onSessionEnded])

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    setErrors([])
    setSubmitting(true)

    const result = await addWeight(petId, Number(kilograms), measuredOn)

    setSubmitting(false)
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else {
      setKilograms('')
      setAdded((count) => count + 1)
    }
  }

  return (
    <section className="card">
      <h3>Weight</h3>
      {weights && (
        <p>
          {weights.length > 0
            ? `Current weight: ${weights[0].kilograms} kg (${weights[0].measuredOn})`
            : 'No weight recorded.'}
        </p>
      )}
      {!readOnly && (
        <form className="form-inline" aria-label="Add weight" onSubmit={(event) => void submit(event)}>
          <label>
            Weight (kg)
            <input
              type="number"
              required
              min="0.001"
              max="2000"
              step="0.001"
              value={kilograms}
              onChange={(event) => setKilograms(event.target.value)}
            />
          </label>
          <label>
            Weighed on
            <input
              type="date"
              required
              max={today()}
              value={measuredOn}
              onChange={(event) => setMeasuredOn(event.target.value)}
            />
          </label>
          <button type="submit" disabled={submitting}>
            Add weight
          </button>
        </form>
      )}
      <Errors messages={errors} />
      {weights && weights.length > 0 && (
        <div className="table-scroll">
          <table aria-label="Weight history">
            <thead>
              <tr>
                <th>Date</th>
                <th>Weight (kg)</th>
              </tr>
            </thead>
            <tbody>
              {weights.map((entry) => (
                <tr key={entry.id}>
                  <td>{entry.measuredOn}</td>
                  <td>{entry.kilograms}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

export default WeightSection
