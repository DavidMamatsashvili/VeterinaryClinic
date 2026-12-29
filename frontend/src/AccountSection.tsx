import { useState, type SubmitEvent } from 'react'
import { createAccount, resetPassword, type Employee } from './employees'
import Errors from './Errors'
import PasswordFields from './PasswordFields'

type Props = { employee: Employee; onChanged: (employee: Employee) => void; onSessionEnded: () => void }

/** Creates the employee's account, or resets its password. Existing passwords are never available. */
function AccountSection({ employee, onChanged, onSessionEnded }: Props) {
  const [userName, setUserName] = useState('')
  const [{ password, confirmation }, setPasswords] = useState({ password: '', confirmation: '' })
  const [errors, setErrors] = useState<string[]>([])
  const [message, setMessage] = useState<string>()
  const [submitting, setSubmitting] = useState(false)
  const hasAccount = employee.userName !== null

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    setMessage(undefined)

    if (password !== confirmation) {
      setErrors(['The passwords do not match.'])
      return
    }

    setErrors([])
    setSubmitting(true)
    const result = hasAccount
      ? await resetPassword(employee.id, password)
      : await createAccount(employee.id, { userName, password })
    setSubmitting(false)

    if (result.status === 'signedOut') {
      onSessionEnded()
    } else if (result.status === 'refused') {
      setErrors(result.messages)
    } else {
      setPasswords({ password: '', confirmation: '' })
      setMessage(hasAccount ? 'The password was reset.' : 'The account was created.')
      if (result.data) onChanged(result.data)
    }
  }

  return (
    <section className="card">
      <h3>Sign-in account</h3>
      <p>{hasAccount ? `User name: ${employee.userName}` : 'This employee has no account.'}</p>
      <form aria-label="Sign-in account" onSubmit={(event) => void submit(event)}>
        <div className="form-grid">
          {!hasAccount && (
            <label>
              User name
              <input
                autoComplete="off"
                required
                maxLength={64}
                value={userName}
                onChange={(event) => setUserName(event.target.value)}
              />
            </label>
          )}
          <PasswordFields
            label={hasAccount ? 'New password' : 'Password'}
            password={password}
            confirmation={confirmation}
            onChange={(password, confirmation) => setPasswords({ password, confirmation })}
          />
        </div>
        <Errors messages={errors} />
        {message && <p role="status">{message}</p>}
        <button type="submit" disabled={submitting}>
          {hasAccount ? 'Reset password' : 'Create account'}
        </button>
      </form>
    </section>
  )
}

export default AccountSection
