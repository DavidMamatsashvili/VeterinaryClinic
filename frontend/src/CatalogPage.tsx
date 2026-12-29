import { useCallback, useEffect, useState, type SubmitEvent } from 'react'
import { send, toResult } from './api'
import Errors from './Errors'
import PageHeader from './PageHeader'
import StatusBadge from './StatusBadge'

export type Column = { key: string; label: string; type: 'text' | 'number' | 'checkbox'; step?: string }

type Entry = { id: number; isActive: boolean } & Record<string, string | number | boolean>

type Props = { title: string; url: string; columns: readonly Column[]; onSessionEnded: () => void }

const blank = (columns: readonly Column[]) =>
  Object.fromEntries(columns.map((c) => [c.key, c.type === 'checkbox' ? false : ''])) as Record<
    string,
    string | boolean
  >

/** A catalog of priced entries: listed, added, edited and switched on or off. */
function CatalogPage({ title, url, columns, onSessionEnded }: Props) {
  const [entries, setEntries] = useState<Entry[]>()
  const [editing, setEditing] = useState<number>()
  const [fields, setFields] = useState(() => blank(columns))
  const [errors, setErrors] = useState<string[]>([])

  const load = useCallback(async () => {
    const result = await toResult<Entry[]>(fetch(url))
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else setEntries(result.data)
  }, [url, onSessionEnded])

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    void load()
  }, [load])

  function clearForm() {
    setEditing(undefined)
    setFields(blank(columns))
  }

  async function apply(request: Promise<Response>, onDone?: () => void) {
    setErrors([])
    const result = await toResult<Entry>(request)
    if (result.status === 'signedOut') onSessionEnded()
    else if (result.status === 'refused') setErrors(result.messages)
    else {
      onDone?.()
      await load()
    }
  }

  function save(event: SubmitEvent) {
    event.preventDefault()
    const body = Object.fromEntries(
      columns.map((c) => [c.key, c.type === 'number' ? Number(fields[c.key]) : fields[c.key]]),
    )
    void apply(editing ? send('PUT', `${url}/${editing}`, body) : send('POST', url, body), clearForm)
  }

  function edit(entry: Entry) {
    setEditing(entry.id)
    setFields(
      Object.fromEntries(columns.map((c) => [c.key, c.type === 'checkbox' ? !!entry[c.key] : String(entry[c.key])])),
    )
  }

  return (
    <section className="page">
      <PageHeader title={title} />
      <form className="card" aria-label={editing ? 'Edit entry' : 'New entry'} onSubmit={save}>
        <h3>{editing ? 'Edit entry' : 'New entry'}</h3>
        <div className="form-grid">
          {columns.map((c) => (
            <label key={c.key} className={c.type === 'checkbox' ? 'inline' : undefined}>
              {c.type === 'checkbox' ? (
                <input
                  type="checkbox"
                  checked={!!fields[c.key]}
                  onChange={(e) => setFields({ ...fields, [c.key]: e.target.checked })}
                />
              ) : null}
              {c.label}
              {c.type === 'checkbox' ? null : (
                <input
                  type={c.type}
                  required
                  min={c.type === 'number' ? 0 : undefined}
                  step={c.step}
                  value={String(fields[c.key])}
                  onChange={(e) => setFields({ ...fields, [c.key]: e.target.value })}
                />
              )}
            </label>
          ))}
        </div>
        <Errors messages={errors} />
        <div className="actions">
          <button type="submit">{editing ? 'Save' : 'Add'}</button>
          {editing && (
            <button type="button" onClick={clearForm}>
              Cancel
            </button>
          )}
        </div>
      </form>
      <div className="table-scroll">
        <table>
          <thead>
            <tr>
              {columns.map((c) => (
                <th key={c.key}>{c.label}</th>
              ))}
              <th>Status</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            {entries?.map((entry) => (
              <tr key={entry.id}>
                {columns.map((c) => (
                  <td key={c.key}>{c.type === 'checkbox' ? (entry[c.key] ? 'Yes' : 'No') : String(entry[c.key])}</td>
                ))}
                <td>
                  <StatusBadge status={entry.isActive ? 'Active' : 'Deactivated'} />
                </td>
                <td>
                  <div className="actions">
                    <button type="button" onClick={() => edit(entry)}>
                      Edit
                    </button>
                    <button
                      type="button"
                      className={entry.isActive ? 'button--danger' : undefined}
                      onClick={() => {
                        if (entry.isActive && !window.confirm(`Deactivate ${entry.name}?`)) return
                        void apply(send('POST', `${url}/${entry.id}/${entry.isActive ? 'deactivate' : 'activate'}`))
                      }}
                    >
                      {entry.isActive ? 'Deactivate' : 'Activate'}
                    </button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  )
}

export default CatalogPage
