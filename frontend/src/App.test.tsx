import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import App from './App'

type Reply = { status: number; body?: string }

const user = (role: string) => ({ status: 200, body: JSON.stringify({ userName: 'sam', fullName: 'Sam Reed', role }) })

/** Answers each URL in turn from its list, repeating the last reply. */
function stubBackend(replies: Record<string, Reply | Reply[]> = {}) {
  const queues: Record<string, Reply[]> = Object.fromEntries(
    Object.entries({
      '/api/health': { status: 200, body: 'Healthy' },
      '/api/auth/me': { status: 401 },
      '/api/auth/csrf-token': { status: 200, body: JSON.stringify({ token: 'csrf-value' }) },
      ...replies,
    }).map(([url, reply]) => [url, [reply].flat()]),
  )
  const fetchMock = vi.fn(async (url: string, _init?: RequestInit) => {
    const queue = queues[url]
    const reply = queue.length > 1 ? queue.shift()! : queue[0]
    return new Response(reply.status === 204 ? null : (reply.body ?? ''), { status: reply.status })
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

async function submitSignIn() {
  fireEvent.change(await screen.findByLabelText('User name'), { target: { value: 'sam' } })
  fireEvent.change(screen.getByLabelText('Password'), { target: { value: 'typed-password' } })
  fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it.each([
  { status: 200, body: 'Healthy', message: 'Backend and database are healthy.' },
  { status: 503, body: 'Unhealthy', message: 'Backend is running, but the database is unreachable.' },
  { status: 500, body: '', message: 'Backend is unreachable.' },
])('shows the health result for HTTP $status', async ({ status, body, message }) => {
  const fetchMock = stubBackend({ '/api/health': { status, body } })

  render(<App />)

  expect(await screen.findByText(message)).toBeDefined()
  expect(fetchMock).toHaveBeenCalledWith('/api/health', expect.anything())
})

it.each(['Administrator', 'Veterinarian'])('signs in an %s with the CSRF token', async (role) => {
  const fetchMock = stubBackend({ '/api/auth/sign-in': user(role) })

  render(<App />)
  await submitSignIn()

  expect(await screen.findByText(`Signed in as Sam Reed (${role}).`)).toBeDefined()
  expect(screen.getByRole('navigation', { name: 'Main' })).toBeDefined()
  expect(screen.queryByLabelText('Password')).toBeNull()
  expect(fetchMock).toHaveBeenCalledWith('/api/auth/sign-in', {
    method: 'POST',
    headers: { 'X-CSRF-TOKEN': 'csrf-value', 'Content-Type': 'application/json' },
    body: JSON.stringify({ userName: 'sam', password: 'typed-password' }),
  })
})

it.each([
  { status: 401, message: 'Invalid user name or password.' },
  { status: 500, message: 'Sign-in is not available. Try again.' },
])('stays on the form and clears the password after HTTP $status', async ({ status, message }) => {
  stubBackend({ '/api/auth/sign-in': { status } })

  render(<App />)
  await submitSignIn()

  expect((await screen.findByRole('alert')).textContent).toBe(message)
  expect(screen.getByLabelText<HTMLInputElement>('Password').value).toBe('')
})

it('shows the signed-in user when a session already exists', async () => {
  stubBackend({ '/api/auth/me': user('Veterinarian') })

  render(<App />)

  expect(await screen.findByText('Signed in as Sam Reed (Veterinarian).')).toBeDefined()
  expect(screen.queryByLabelText('Password')).toBeNull()
})

it('offers sign-in with a warning when the session cannot be checked', async () => {
  stubBackend({ '/api/auth/me': { status: 500 } })

  render(<App />)

  expect((await screen.findByRole('alert')).textContent).toBe('Could not check whether you are signed in.')
  expect(screen.getByLabelText('Password')).toBeDefined()
})

it.each([204, 401])('returns to the form when sign-out answers HTTP %s', async (status) => {
  const fetchMock = stubBackend({ '/api/auth/me': user('Administrator'), '/api/auth/sign-out': { status } })

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Sign out' }))

  expect(await screen.findByLabelText('Password')).toBeDefined()
  expect(fetchMock).toHaveBeenCalledWith('/api/auth/sign-out', {
    method: 'POST',
    headers: { 'X-CSRF-TOKEN': 'csrf-value' },
    body: undefined,
  })
})

it.each([400, 500])('stays signed in when sign-out fails with HTTP %s', async (status) => {
  stubBackend({ '/api/auth/me': user('Administrator'), '/api/auth/sign-out': { status } })

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Sign out' }))

  expect((await screen.findByRole('alert')).textContent).toBe('Sign-out failed. You are still signed in.')
  expect(screen.getByText('Signed in as Sam Reed (Administrator).')).toBeDefined()
})
