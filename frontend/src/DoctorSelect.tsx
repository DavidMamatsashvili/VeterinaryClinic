import { listDoctors } from './appointments'
import { useLoaded } from './useLoaded'

type Props = {
  value: string
  onChange: (value: string) => void
  label: string
  onSessionEnded: () => void
  /** The doctor already assigned who can no longer treat, and so is not among the listed ones. */
  unavailable?: { id: number; fullName: string }
}

function DoctorSelect({ value, onChange, label, onSessionEnded, unavailable }: Props) {
  const { data } = useLoaded(listDoctors, 'doctors', onSessionEnded)

  return (
    <label>
      {label}
      <select value={value} onChange={(e) => onChange(e.target.value)}>
        <option value="">{label === 'Doctor' ? 'Not assigned' : 'Any'}</option>
        {unavailable && <option value={unavailable.id}>{unavailable.fullName} (can no longer treat)</option>}
        {data?.map((doctor) => (
          <option key={doctor.id} value={doctor.id}>
            {doctor.fullName}
          </option>
        ))}
      </select>
    </label>
  )
}

export default DoctorSelect
