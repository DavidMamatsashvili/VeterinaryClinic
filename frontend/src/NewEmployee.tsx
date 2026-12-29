import { useState, type SubmitEvent } from 'react'
import EmployeeFields from './EmployeeFields'
import { emptyFields, toInput } from './employeeForm'
import { createEmployee } from './employees'
import Errors from './Errors'
import PasswordFields from './PasswordFields'
import PageHeader from './PageHeader'

function NewEmployee({ onSessionEnded }: { onSessionEnded: () => void }) {
  const [fields, setFields] = useState(emptyFields)
  const [withAccount, setWithAccount] = useState(true)
  const [userName, setUserName] = useState('')
  const [{ password, confirmation }, setPasswords] = useState({ password: '', confirmation: '' })
  const [errors, setErrors] = useState<string[]>([])
  const [submitting, setSubmitting] = useState(false)

  async function submit(event: SubmitEvent) {
    event.preventDefault()

    if (withAccount && password !== confirmation) {
      setErrors(['The passwords do not match.'])
      return
    }

    setErrors([])
    setSubmitting(true)
    const result = await createEmployee(toInput(fields), withAccount ? { userName, password } : null)

    if (result.status === 'ok') {
      window.location.hash = '#/employees'
      return
    }

    setSubmitting(false)
    if (result.status === 'signedOut') onSessionEnded()
    else setErrors(result.messages)
  }

  return (
    <section className="page narrow">
      <PageHeader title="New employee" back={{ href: '#/employees', label: 'Back to employees' }} />
      <form className="card" onSubmit={(event) => void submit(event)}>
        <EmployeeFields value={fields} onChange={setFields} />
        <label className="inline">
          <input type="checkbox" checked={withAccount} onChange={(event) => setWithAccount(event.target.checked)} />
          Create a sign-in account
        </label>
        {withAccount && (
          <div className="form-grid">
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
            <PasswordFields
              label="Password"
              password={password}
              confirmation={confirmation}
              onChange={(password, confirmation) => setPasswords({ password, confirmation })}
            />
          </div>
        )}
        <Errors messages={errors} />
        <button type="submit" disabled={submitting}>
          Create employee
        </button>
      </form>
    </section>
  )
}

export default NewEmployee
