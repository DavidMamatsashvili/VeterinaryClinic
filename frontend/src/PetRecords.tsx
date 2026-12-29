import { send, toResult } from './api'
import { when } from './appointments'
import Errors from './Errors'
import { useState } from 'react'
import { useLoaded } from './useLoaded'

type Photo = { id: number }
type Vaccination = { date: string; name: string; appointmentId: number; performerName: string }

type Props = { petId: number; canUpload: boolean; onSessionEnded: () => void }

/** The photos and vaccinations on a pet card. */
function PetRecords({ petId, canUpload, onSessionEnded }: Props) {
  const url = `/api/pets/${petId}`
  const [added, setAdded] = useState(0)
  const photos = useLoaded(() => toResult<Photo[]>(fetch(`${url}/photos`)), `${petId}:${added}`, onSessionEnded)
  const vaccinations = useLoaded(
    () => toResult<Vaccination[]>(fetch(`${url}/vaccinations`)),
    String(petId),
    onSessionEnded,
  )

  async function upload(input: HTMLInputElement) {
    const file = input.files?.[0]
    if (!file) return
    const body = new FormData()
    body.append('file', file)
    const result = await toResult<void>(send('POST', `${url}/photos`, body))
    input.value = ''
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') photos.setErrors(result.messages)
    else setAdded((count) => count + 1)
  }

  return (
    <>
      <section className="card">
        <h3>Photos</h3>
        <Errors messages={photos.errors} />
        {photos.data?.length === 0 && <p className="muted">No photos.</p>}
        <div className="photos">
          {photos.data?.map((photo) => (
            <img key={photo.id} className="pet-photo" src={`${url}/photos/${photo.id}`} alt="Pet" />
          ))}
        </div>
        {canUpload && (
          <label>
            Add a photo (JPEG or PNG)
            <input type="file" accept="image/jpeg,image/png" onChange={(e) => void upload(e.target)} />
          </label>
        )}
      </section>
      <section className="card">
        <h3>Vaccinations</h3>
        <Errors messages={vaccinations.errors} />
        <p className="muted">Recorded by adding a vaccination service to a visit during treatment.</p>
        {vaccinations.data?.length === 0 && <p className="muted">No vaccinations.</p>}
        <ul className="list">
          {vaccinations.data?.map((v, index) => (
            <li key={index}>
              <a href={`#/appointments/${v.appointmentId}`}>{when(v.date)}</a>
              <span>
                {v.name} ({v.performerName})
              </span>
            </li>
          ))}
        </ul>
      </section>
    </>
  )
}

export default PetRecords
