import { useEffect, useState } from 'react'
import { listEmployees, setEmployeeActive, type Employee } from './employees'
import Errors from './Errors'
import Icon from './Icon'
import PageHeader from './PageHeader'
import StatusBadge from './StatusBadge'

type Props = { currentUserName: string; onSessionEnded: () => void }

function EmployeeList({ currentUserName, onSessionEnded }: Props) {
  const [employees, setEmployees] = useState<Employee[]>()
  const [errors, setErrors] = useState<string[]>([])
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    const controller = new AbortController()

    void listEmployees(controller.signal).then((result) => {
      if (controller.signal.aborted) return
      if (result.status === 'signedOut') onSessionEnded()
      else if (result.status === 'refused') setErrors(result.messages)
      else setEmployees(result.data)
    })

    return () => controller.abort()
  }, [onSessionEnded])

  async function setActive(employee: Employee) {
    setErrors([])
    setSubmitting(true)

    const result = await setEmployeeActive(employee.id, !employee.isActive)

    setSubmitting(false)
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else setEmployees((current) => current?.map((e) => (e.id === result.data.id ? result.data : e)))
  }

  return (
    <section className="page">
      <PageHeader title="Employees">
        <a className="button button--primary" href="#/employees/new">
          <Icon name="plus" />
          New employee
        </a>
      </PageHeader>
      <Errors messages={errors} />
      {!employees && errors.length === 0 && <p className="loading">Loading...</p>}
      {employees && (
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>Name</th>
                <th>Role</th>
                <th>Specialization</th>
                <th>Rating</th>
                <th>User name</th>
                <th>Status</th>
                <th>Action</th>
              </tr>
            </thead>
            <tbody>
              {employees.map((employee) => (
                <tr key={employee.id}>
                  <td>
                    <a href={`#/employees/${employee.id}`}>{employee.fullName}</a>
                  </td>
                  <td>{employee.role}</td>
                  <td>{employee.specialization}</td>
                  <td>{employee.rating}</td>
                  <td>{employee.userName ?? 'No account'}</td>
                  <td>
                    <StatusBadge status={employee.isActive ? 'Active' : 'Deactivated'} />
                  </td>
                  <td>
                    {employee.userName !== currentUserName && (
                      <button
                        type="button"
                        className={employee.isActive ? 'button--danger' : undefined}
                        disabled={submitting}
                        aria-label={`${employee.isActive ? 'Deactivate' : 'Activate'} ${employee.fullName}`}
                        onClick={() => void setActive(employee)}
                      >
                        {employee.isActive ? 'Deactivate' : 'Activate'}
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

export default EmployeeList
