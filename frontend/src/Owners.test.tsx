import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import App from './App'
import type { Owner } from './owners'

type Reply = { status: number; body?: unknown }

const nino: Owner = { id: 3, fullName: 'Nino Green', phone: '555 0100', email: 'nino@example.org', archivedAt: null }

const archived: Owner = { ...nino, archivedAt: '2026-12-28T10:00:00+00:00' }

/** Answers by method and URL. Anything not listed fails the test with HTTP 599. */
function stubBackend(replies: Record<string, Reply>) {
  const all: Record<string, Reply> = {
    'GET /api/health': { status: 200, body: 'Healthy' },
    'GET /api/auth/me': { status: 200, body: { userName: 'sam', fullName: 'Sam Reed', role: 'Administrator' } },
    'GET /api/auth/csrf-token': { status: 200, body: { token: 'csrf-value' } },
    'GET /api/owners/3/pets?archived=false': { status: 200, body: [] },
    'GET /api/owners/3/history': { status: 200, body: [] },
    ...replies,
  }
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const reply = all[`${init?.method ?? 'GET'} ${url}`] ?? { status: 599 }
    return new Response(JSON.stringify(reply.body ?? {}), { status: reply.status })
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

it('lists active owners and, on request, archived ones', async () => {
  stubBackend({
    'GET /api/owners?archived=false': { status: 200, body: [nino] },
    'GET /api/owners?archived=true': { status: 200, body: [{ ...archived, id: 4, fullName: 'Old Client' }] },
  })

  open('#/owners')
  expect(await screen.findByRole('link', { name: 'Nino Green' })).toBeDefined()
  fireEvent.click(screen.getByLabelText('Show archived owners'))

  expect(await screen.findByRole('link', { name: 'Old Client' })).toBeDefined()
  expect(screen.queryByRole('link', { name: 'Nino Green' })).toBeNull()
})

it('creates an owner without an email and opens the card', async () => {
  const fetchMock = stubBackend({
    'POST /api/owners': { status: 201, body: { ...nino, email: null } },
    'GET /api/owners/3': { status: 200, body: { ...nino, email: null } },
  })

  open('#/owners/new')
  await screen.findByLabelText('Full name')
  type('Full name', 'Nino Green')
  type('Phone', '555 0100')
  click('Create owner')

  expect(await screen.findByText('Status: Active')).toBeDefined()
  expect(window.location.hash).toBe('#/owners/3')
  expect(writes(fetchMock)).toEqual([
    ['POST', '/api/owners', { fullName: 'Nino Green', phone: '555 0100', email: null }],
  ])
})

it('shows the reasons the server refuses an owner', async () => {
  stubBackend({
    'POST /api/owners': { status: 400, body: { errors: { Phone: ['Phone must have 5 to 15 digits.'] } } },
  })

  open('#/owners/new')
  await screen.findByLabelText('Full name')
  type('Full name', 'Nino Green')
  type('Phone', 'abc')
  click('Create owner')

  expect((await screen.findByRole('alert')).textContent).toBe('Phone must have 5 to 15 digits.')
  expect(window.location.hash).toBe('#/owners/new')
})

it('edits an owner', async () => {
  const fetchMock = stubBackend({
    'GET /api/owners/3': { status: 200, body: nino },
    'PUT /api/owners/3': { status: 200, body: { ...nino, phone: '555 0123' } },
  })

  open('#/owners/3')
  await screen.findByDisplayValue('Nino Green')
  type('Phone', '555 0123')
  click('Save')

  expect(await screen.findByText('Saved.')).toBeDefined()
  expect(writes(fetchMock)).toEqual([
    ['PUT', '/api/owners/3', { fullName: 'Nino Green', phone: '555 0123', email: 'nino@example.org' }],
  ])
})

it('archives an owner, which makes the card read-only', async () => {
  const fetchMock = stubBackend({
    'GET /api/owners/3': { status: 200, body: nino },
    'DELETE /api/owners/3': { status: 200, body: archived },
  })

  open('#/owners/3')
  await screen.findByDisplayValue('Nino Green')
  click('Archive')

  expect(await screen.findByText('The owner was archived.')).toBeDefined()
  expect(screen.getByText(/^Status: Archived on /)).toBeDefined()
  expect(screen.queryByRole('button', { name: 'Save' })).toBeNull()
  expect(screen.getByLabelText('Full name').matches(':disabled')).toBe(true)
  expect(writes(fetchMock)).toEqual([['DELETE', '/api/owners/3', undefined]])
})

it('restores an archived owner', async () => {
  const fetchMock = stubBackend({
    'GET /api/owners/3': { status: 200, body: archived },
    'POST /api/owners/3/restore': { status: 200, body: nino },
  })

  open('#/owners/3')
  fireEvent.click(await screen.findByRole('button', { name: 'Restore' }))

  expect(await screen.findByText('Status: Active')).toBeDefined()
  expect(screen.getByLabelText('Full name').matches(':disabled')).toBe(false)
  expect(screen.getByRole('button', { name: 'Save' })).toBeDefined()
  expect(writes(fetchMock)).toEqual([['POST', '/api/owners/3/restore', undefined]])
})

it('returns to the sign-in form when the session has ended', async () => {
  stubBackend({ 'GET /api/owners?archived=false': { status: 401 } })

  open('#/owners')

  expect(await screen.findByRole('button', { name: 'Sign in' })).toBeDefined()
})

it('neither shows nor requests owners for a veterinarian', async () => {
  const fetchMock = stubBackend({
    'GET /api/auth/me': { status: 200, body: { userName: 'kim', fullName: 'Kim Lee', role: 'Veterinarian' } },
  })

  open('#/owners')

  expect((await screen.findByRole('alert')).textContent).toBe('You do not have access to this page.')
  expect(screen.queryByRole('link', { name: 'Owners' })).toBeNull()
  await waitFor(() => expect(fetchMock.mock.calls.map(([url]) => url)).toContain('/api/health'))
  expect(fetchMock.mock.calls.map(([url]) => url).filter((url) => url.startsWith('/api/owners'))).toEqual([])
})
