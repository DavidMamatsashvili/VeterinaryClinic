import type { Fields } from './ownerForm'

type Props = { value: Fields; onChange: (value: Fields) => void }

function OwnerFields({ value, onChange }: Props) {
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
        Phone
        <input
          type="tel"
          required
          maxLength={32}
          value={value.phone}
          onChange={(event) => onChange({ ...value, phone: event.target.value })}
        />
      </label>
      <label>
        Email
        <input
          type="email"
          maxLength={254}
          value={value.email}
          onChange={(event) => onChange({ ...value, email: event.target.value })}
        />
      </label>
    </div>
  )
}

export default OwnerFields
