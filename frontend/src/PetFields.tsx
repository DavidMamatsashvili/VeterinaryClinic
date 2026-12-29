import { today, type Fields } from './petForm'
import type { Sex, Species } from './pets'

type Props = { value: Fields; onChange: (value: Fields) => void }

function PetFields({ value, onChange }: Props) {
  return (
    <div className="form-grid">
      <label>
        Name
        <input
          required
          maxLength={100}
          value={value.name}
          onChange={(event) => onChange({ ...value, name: event.target.value })}
        />
      </label>
      <label>
        Species
        <select
          value={value.species}
          onChange={(event) => onChange({ ...value, species: event.target.value as Species })}
        >
          <option value="Dog">Dog</option>
          <option value="Cat">Cat</option>
          <option value="Other">Other</option>
        </select>
      </label>
      <label>
        Sex
        <select value={value.sex} onChange={(event) => onChange({ ...value, sex: event.target.value as Sex })}>
          <option value="Female">Female</option>
          <option value="Male">Male</option>
          <option value="Unknown">Unknown</option>
        </select>
      </label>
      <label>
        Breed
        <input
          maxLength={100}
          value={value.breed}
          onChange={(event) => onChange({ ...value, breed: event.target.value })}
        />
      </label>
      <label>
        Date of birth
        <input
          type="date"
          max={today()}
          value={value.dateOfBirth}
          onChange={(event) => onChange({ ...value, dateOfBirth: event.target.value })}
        />
      </label>
      <label>
        Coloring
        <input
          maxLength={100}
          value={value.coloring}
          onChange={(event) => onChange({ ...value, coloring: event.target.value })}
        />
      </label>
      <label>
        Chip or tattoo number
        <input
          maxLength={50}
          value={value.chipNumber}
          onChange={(event) => onChange({ ...value, chipNumber: event.target.value })}
        />
      </label>
    </div>
  )
}

export default PetFields
