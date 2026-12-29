import type { Role } from './auth'
import type { Fields } from './employeeForm'

type Props = { value: Fields; onChange: (value: Fields) => void; roleLocked?: boolean }

function EmployeeFields({ value, onChange, roleLocked = false }: Props) {
  return (
    <div className="form-grid">
      <label>
        Full name
        <input
          required
          maxLength={200}
          value={value.fullName}
          onChange={(event) => onChange({ ...value, fullName: event.target.value })}
        />
      </label>
      <label>
        Role
        <select
          disabled={roleLocked}
          value={value.role}
          onChange={(event) => onChange({ ...value, role: event.target.value as Role })}
        >
          <option value="Administrator">Administrator</option>
          <option value="Veterinarian">Veterinarian</option>
        </select>
      </label>
      <label>
        Specialization
        <input
          maxLength={100}
          value={value.specialization}
          onChange={(event) => onChange({ ...value, specialization: event.target.value })}
        />
      </label>
      <label>
        Rating (1 to 5)
        <input
          type="number"
          min="1"
          max="5"
          step="0.1"
          value={value.rating}
          onChange={(event) => onChange({ ...value, rating: event.target.value })}
        />
      </label>
    </div>
  )
}

export default EmployeeFields
