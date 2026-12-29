import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import App from './App'
import type { Employee } from './employees'

type Reply = { status: number; body?: unknown }

const sam: Employee = {
  id: 1,
  fullName: 'Sam Reed',
  role: 'Administrator',
  specialization: null,
  rating: null,
  isActive: true,
  userName: 'sam',
}

const kim: Employee = {
  id: 2,
  fullName: 'Kim Lee',
  role: 'Veterinarian',
  specialization: 'surgeon',
  rating: 4.5,
  isActive: true,
  userName: 'kim',
}

/** Answers by method and URL. Anything not listed fails the test with HTTP 599. */
function stubBackend(replies: Record<string, Reply>) {
  const all: Record<string, Reply> = {
    'GET /api/health': { status: 200, body: 'Healthy' },
    'GET /api/auth/me': { status: 200, body: { userName: 'sam', fullName: 'Sam Reed', role: 'Administrator' } },
    'GET /api/auth/csrf-token': { status: 200, body: { token: 'csrf-value' } },
    ...replies,
  }
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const reply = all[`${init?.method ?? 'GET'} ${url}`] ?? { status: 599 }
    return new Response(reply.status === 204 ? null : JSON.stringify(reply.body ?? {}), { status: reply.status })
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

/** The method, URL and body of each state-changing request. */
const writes = (fetchMock: ReturnType<typeof stubBackend>) =>
  fetchMock.mock.calls
    .filter(([, init]) => init?.method)
    .map(([url, init]) => {
      expect(init!.headers).toMatchObject({ 'X-CSRF-TOKEN': 'csrf-value' })
      return [init!.method, url, init!.body ? JSON.parse(init!.body as string) : undefined]
    })

const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } })

const click = (name: string) => fireEvent.click(screen.getByRole('button', { name }))

function open(route: string) {
  window.location.hash = route
  render(<App />)
}

beforeEach(() => {
  window.location.hash = ''
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('lists employees and offers no way to deactivate yourself', async () => {
  stubBackend({ 'GET /api/employees': { status: 200, body: [sam, kim] } })

  open('#/employees')

  const row = (await screen.findByRole('link', { name: 'Kim Lee' })).closest('tr')!
  expect(within(row).getByText('surgeon')).toBeDefined()
  expect(within(row).getByText('4.5')).toBeDefined()
  expect(screen.getByRole('button', { name: 'Deactivate Kim Lee' })).toBeDefined()
  expect(screen.queryByRole('button', { name: 'Deactivate Sam Reed' })).toBeNull()
})

it('deactivates and reactivates from the list', async () => {
  const fetchMock = stubBackend({
    'GET /api/employees': { status: 200, body: [kim] },
    'POST /api/employees/2/deactivate': { status: 200, body: { ...kim, isActive: false } },
    'POST /api/employees/2/activate': { status: 200, body: kim },
  })

  open('#/employees')
  fireEvent.click(await screen.findByRole('button', { name: 'Deactivate Kim Lee' }))
  expect(await screen.findByText('Deactivated')).toBeDefined()
  click('Activate Kim Lee')

  expect(await screen.findByText('Active')).toBeDefined()
  expect(writes(fetchMock)).toEqual([
    ['POST', '/api/employees/2/deactivate', undefined],
    ['POST', '/api/employees/2/activate', undefined],
  ])
})

it('creates an employee with an account', async () => {
  const fetchMock = stubBackend({
    'POST /api/employees': { status: 201, body: kim },
    'GET /api/employees': { status: 200, body: [kim] },
  })

  open('#/employees/new')
  await screen.findByLabelText('Full name')
  type('Full name', 'Kim Lee')
  type('Specialization', 'surgeon')
  type('Rating (1 to 5)', '4.5')
  type('User name', 'kim')
  type('Password', 'typed-password')
  type('Confirm password', 'typed-password')
  click('Create employee')

  expect(await screen.findByRole('link', { name: 'Kim Lee' })).toBeDefined()
  expect(writes(fetchMock)).toEqual([
    [
      'POST',
      '/api/employees',
      {
        fullName: 'Kim Lee',
        role: 'Veterinarian',
        specialization: 'surgeon',
        rating: 4.5,
        account: { userName: 'kim', password: 'typed-password' },
      },
    ],
  ])
})

it('creates an employee without an account', async () => {
  const fetchMock = stubBackend({
    'POST /api/employees': { status: 201, body: kim },
    'GET /api/employees': { status: 200, body: [] },
  })

  open('#/employees/new')
  fireEvent.click(await screen.findByLabelText('Create a sign-in account'))
  expect(screen.queryByLabelText('Password')).toBeNull()
  type('Full name', 'Kim Lee')
  click('Create employee')

  await waitFor(() => expect(window.location.hash).toBe('#/employees'))
  expect(writes(fetchMock)).toEqual([
    [
      'POST',
      '/api/employees',
      { fullName: 'Kim Lee', role: 'Veterinarian', specialization: null, rating: null, account: null },
    ],
  ])
})

it('shows the reasons the server refuses a new employee', async () => {
  stubBackend({
    'POST /api/employees': {
      status: 400,
      body: { title: 'One or more validation errors occurred.', errors: { 'Account.Password': ['Too short.'] } },
    },
  })

  open('#/employees/new')
  await screen.findByLabelText('Full name')
  type('Full name', 'Kim Lee')
  type('User name', 'kim')
  type('Password', 'short')
  type('Confirm password', 'short')
  click('Create employee')

  expect((await screen.findByRole('alert')).textContent).toBe('Too short.')
  expect(window.location.hash).toBe('#/employees/new')
})

it('sends nothing when the two passwords differ', async () => {
  const fetchMock = stubBackend({ 'GET /api/employees/2': { status: 200, body: kim } })

  open('#/employees/2')
  await screen.findByLabelText('New password')
  type('New password', 'typed-password')
  type('Confirm password', 'another-password')
  click('Reset password')

  expect((await screen.findByRole('alert')).textContent).toBe('The passwords do not match.')
  expect(writes(fetchMock)).toEqual([])
})

it('edits an employee', async () => {
  const fetchMock = stubBackend({
    'GET /api/employees/2': { status: 200, body: kim },
    'PUT /api/employees/2': { status: 200, body: { ...kim, fullName: 'Kim Park', rating: null } },
  })

  open('#/employees/2')
  await screen.findByDisplayValue('Kim Lee')
  type('Full name', 'Kim Park')
  type('Role', 'Administrator')
  type('Rating (1 to 5)', '')
  click('Save')

  expect(await screen.findByText('Saved.')).toBeDefined()
  expect(writes(fetchMock)).toEqual([
    [
      'PUT',
      '/api/employees/2',
      { fullName: 'Kim Park', role: 'Administrator', specialization: 'surgeon', rating: null },
    ],
  ])
})

it('resets a password and clears the fields', async () => {
  const fetchMock = stubBackend({
    'GET /api/employees/2': { status: 200, body: kim },
    'PUT /api/employees/2/account/password': { status: 204 },
  })

  open('#/employees/2')
  await screen.findByLabelText('New password')
  type('New password', 'typed-password')
  type('Confirm password', 'typed-password')
  click('Reset password')

  expect(await screen.findByText('The password was reset.')).toBeDefined()
  expect(screen.getByLabelText<HTMLInputElement>('New password').value).toBe('')
  expect(writes(fetchMock)).toEqual([['PUT', '/api/employees/2/account/password', { password: 'typed-password' }]])
})

it('creates an account for an employee without one', async () => {
  const fetchMock = stubBackend({
    'GET /api/employees/2': { status: 200, body: { ...kim, userName: null } },
    'POST /api/employees/2/account': { status: 200, body: kim },
  })

  open('#/employees/2')
  await screen.findByText('This employee has no account.')
  type('User name', 'kim')
  type('Password', 'typed-password')
  type('Confirm password', 'typed-password')
  click('Create account')

  expect(await screen.findByText('User name: kim')).toBeDefined()
  expect(screen.getByRole('button', { name: 'Reset password' })).toBeDefined()
  expect(writes(fetchMock)).toEqual([
    ['POST', '/api/employees/2/account', { userName: 'kim', password: 'typed-password' }],
  ])
})

it('locks your own role and offers no deactivation on your own page', async () => {
  stubBackend({ 'GET /api/employees/1': { status: 200, body: sam } })

  open('#/employees/1')

  expect((await screen.findByLabelText<HTMLSelectElement>('Role')).disabled).toBe(true)
  expect(screen.queryByRole('button', { name: 'Deactivate' })).toBeNull()
})

it('returns to the sign-in form when the session has ended', async () => {
  stubBackend({ 'GET /api/employees': { status: 401 } })

  open('#/employees')

  expect(await screen.findByRole('button', { name: 'Sign in' })).toBeDefined()
  expect(screen.queryByRole('heading', { name: 'Employees' })).toBeNull()
})

it('neither shows nor requests employees for a veterinarian', async () => {
  const fetchMock = stubBackend({
    'GET /api/auth/me': { status: 200, body: { userName: 'kim', fullName: 'Kim Lee', role: 'Veterinarian' } },
  })

  open('#/employees')

  expect((await screen.findByRole('alert')).textContent).toBe('You do not have access to this page.')
  expect(screen.queryByRole('link', { name: 'Employees' })).toBeNull()
  expect(fetchMock.mock.calls.map(([url]) => url)).not.toContain('/api/employees')
})
