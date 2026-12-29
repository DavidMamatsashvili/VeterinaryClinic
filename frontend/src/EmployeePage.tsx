import { useEffect, useState, type SubmitEvent } from 'react'
import AccountSection from './AccountSection'
import EmployeeFields from './EmployeeFields'
import { emptyFields, toFields, toInput } from './employeeForm'
import type { Result } from './api'
import { getEmployee, setEmployeeActive, updateEmployee, type Employee } from './employees'
import Errors from './Errors'
import PageHeader from './PageHeader'

type Props = { id: number; currentUserName: string; onSessionEnded: () => void }

function EmployeePage({ id, currentUserName, onSessionEnded }: Props) {
  const [employee, setEmployee] = useState<Employee>()
  const [fields, setFields] = useState(emptyFields)
  const [errors, setErrors] = useState<string[]>([])
  const [message, setMessage] = useState<string>()
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    const controller = new AbortController()

    void getEmployee(id, controller.signal).then((result) => {
      if (controller.signal.aborted) return
      if (result.status === 'signedOut') onSessionEnded()
      else if (result.status === 'refused') setErrors(result.messages)
      else {
        setEmployee(result.data)
        setFields(toFields(result.data))
      }
    })

    return () => controller.abort()
  }, [id, onSessionEnded])

  async function change(request: () => Promise<Result<Employee>>, done: string, apply: (saved: Employee) => void) {
    setErrors([])
    setMessage(undefined)
    setSubmitting(true)

    const result = await request()

    setSubmitting(false)
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else {
      apply(result.data)
      setMessage(done)
    }
  }

  function save(event: SubmitEvent) {
    event.preventDefault()
    void change(
      () => updateEmployee(id, toInput(fields)),
      'Saved.',
      (saved) => {
        setEmployee(saved)
        setFields(toFields(saved))
      },
    )
  }

  const own = employee?.userName === currentUserName

  return (
    <section className="page narrow">
      <PageHeader title="Employee" back={{ href: '#/employees', label: 'Back to employees' }} />
      <Errors messages={errors} />
      {!employee && errors.length === 0 && <p className="loading">Loading...</p>}
      {employee && (
        <>
          <div className="card">
            <form aria-label="Employee details" onSubmit={save}>
              <EmployeeFields value={fields} onChange={setFields} roleLocked={own} />
              <button type="submit" disabled={submitting}>
                Save
              </button>
            </form>
            {message && <p role="status">{message}</p>}
            <div className="actions divided">
              <p className="badge-line" data-status={employee.isActive ? 'Active' : 'Deactivated'}>
                Status: {employee.isActive ? 'Active' : 'Deactivated'}
              </p>
              {!own && (
                <button
                  type="button"
                  className={employee.isActive ? 'button--danger' : undefined}
                  disabled={submitting}
                  onClick={() =>
                    void change(
                      () => setEmployeeActive(id, !employee.isActive),
                      employee.isActive ? 'The employee was deactivated.' : 'The employee was activated.',
                      // Only the state changed, so whatever is being typed in the form is kept.
                      setEmployee,
                    )
                  }
                >
                  {employee.isActive ? 'Deactivate' : 'Activate'}
                </button>
              )}
            </div>
          </div>
          <AccountSection employee={employee} onChanged={setEmployee} onSessionEnded={onSessionEnded} />
        </>
      )}
    </section>
  )
}

export default EmployeePage
