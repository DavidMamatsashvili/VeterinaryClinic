type Props = {
  label: string
  password: string
  confirmation: string
  onChange: (password: string, confirmation: string) => void
}

/** A new password, typed twice. The server decides whether it is acceptable. */
function PasswordFields({ label, password, confirmation, onChange }: Props) {
  return (
    <>
      <label>
        {label}
        <input
          type="password"
          autoComplete="new-password"
          required
          maxLength={128}
          value={password}
          onChange={(event) => onChange(event.target.value, confirmation)}
        />
      </label>
      <label>
        Confirm password
        <input
          type="password"
          autoComplete="new-password"
          required
          maxLength={128}
          value={confirmation}
          onChange={(event) => onChange(password, event.target.value)}
        />
      </label>
    </>
  )
}

export default PasswordFields
