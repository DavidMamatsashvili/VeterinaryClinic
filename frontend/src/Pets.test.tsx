import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import App from './App'
import type { Owner } from './owners'
import type { Pet, WeightEntry } from './pets'

type Reply = { status: number; body?: unknown }

const nino: Owner = { id: 3, fullName: 'Nino Green', phone: '555 0100', email: null, archivedAt: null }
const dato: Owner = { id: 4, fullName: 'Dato Brown', phone: '555 0111', email: null, archivedAt: null }

const older: WeightEntry = { id: 1, measuredOn: '2026-11-01', kilograms: 4.2 }
const latest: WeightEntry = { id: 2, measuredOn: '2026-12-01', kilograms: 4.5 }

const milo: Pet = {
  id: 7,
  name: 'Milo',
  species: 'Cat',
  sex: 'Male',
  breed: null,
  dateOfBirth: null,
  coloring: null,
  chipNumber: null,
  archivedAt: null,
  owner: { id: 3, fullName: 'Nino Green', isArchived: false },
  currentWeight: latest,
}

/** Answers by method and URL, each from its list, repeating the last reply. Anything else is HTTP 599. */
function stubBackend(replies: Record<string, Reply | Reply[]>) {
  const all: Record<string, Reply[]> = Object.fromEntries(
    Object.entries({
      'GET /api/health': { status: 200, body: 'Healthy' },
      'GET /api/auth/me': { status: 200, body: { userName: 'sam', fullName: 'Sam Reed', role: 'Administrator' } },
      'GET /api/auth/csrf-token': { status: 200, body: { token: 'csrf-value' } },
      'GET /api/owners?archived=false': { status: 200, body: [dato, nino] },
      'GET /api/owners/3': { status: 200, body: nino },
      'GET /api/owners/3/pets?archived=false': { status: 200, body: [milo] },
      'GET /api/pets/7': { status: 200, body: milo },
      'GET /api/pets/7/weights': { status: 200, body: [latest, older] },
      'GET /api/pets/7/history': { status: 200, body: [] },
      'GET /api/pets/7/photos': { status: 200, body: [] },
      'GET /api/pets/7/vaccinations': { status: 200, body: [] },
      'GET /api/owners/3/history': { status: 200, body: [] },
      ...replies,
    }).map(([request, reply]) => [request, [reply].flat()]),
  )
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const queue = all[`${init?.method ?? 'GET'} ${url}`] ?? [{ status: 599 }]
    const reply = queue.length > 1 ? queue.shift()! : queue[0]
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

it('lists an owner’s pets with their current weight, and the archived ones on request', async () => {
  stubBackend({
    'GET /api/owners/3/pets?archived=true': { status: 200, body: [{ ...milo, id: 8, name: 'Old Tom' }] },
  })

  open('#/owners/3')
  const row = (await screen.findByRole('link', { name: 'Milo' })).closest('tr')!
  expect(within(row).getByText('4.5')).toBeDefined()
  expect(screen.getByRole('link', { name: 'Register pet' })).toBeDefined()
  fireEvent.click(screen.getByLabelText('Show archived pets'))

  expect(await screen.findByRole('link', { name: 'Old Tom' })).toBeDefined()
  expect(screen.queryByRole('link', { name: 'Milo' })).toBeNull()
})

it('lists an archived owner’s pets but offers no registration', async () => {
  stubBackend({ 'GET /api/owners/3': { status: 200, body: { ...nino, archivedAt: '2026-12-28T10:00:00Z' } } })

  open('#/owners/3')

  expect(await screen.findByRole('link', { name: 'Milo' })).toBeDefined()
  expect(screen.queryByRole('link', { name: 'Register pet' })).toBeNull()
})

it('registers a pet for the owner and opens its card', async () => {
  const fetchMock = stubBackend({ 'POST /api/pets': { status: 201, body: milo } })

  open('#/owners/3/new-pet')
  await screen.findByLabelText('Name')
  type('Name', 'Milo')
  type('Species', 'Cat')
  type('Sex', 'Male')
  click('Register pet')

  expect(await screen.findByText('Status: Active')).toBeDefined()
  expect(window.location.hash).toBe('#/pets/7')
  expect(writes(fetchMock)).toEqual([
    [
      'POST',
      '/api/pets',
      {
        ownerId: 3,
        name: 'Milo',
        species: 'Cat',
        sex: 'Male',
        breed: null,
        dateOfBirth: null,
        coloring: null,
        chipNumber: null,
      },
    ],
  ])
})

it('edits a pet without sending an owner', async () => {
  const fetchMock = stubBackend({ 'PUT /api/pets/7': { status: 200, body: { ...milo, name: 'Milou' } } })

  open('#/pets/7')
  await screen.findByDisplayValue('Milo')
  type('Name', 'Milou')
  type('Date of birth', '2020-05-04')
  click('Save')

  expect(await screen.findByText('Saved.')).toBeDefined()
  expect(writes(fetchMock)[0][2]).toEqual({
    name: 'Milou',
    species: 'Cat',
    sex: 'Male',
    breed: null,
    dateOfBirth: '2020-05-04',
    coloring: null,
    chipNumber: null,
  })
})

it('shows the weight history and reads it again after adding an entry', async () => {
  const added: WeightEntry = { id: 3, measuredOn: '2026-12-20', kilograms: 4.75 }
  const fetchMock = stubBackend({
    'GET /api/pets/7/weights': [
      { status: 200, body: [latest, older] },
      { status: 200, body: [added, latest, older] },
    ],
    'POST /api/pets/7/weights': { status: 204 },
  })

  open('#/pets/7')
  expect(await screen.findByText('Current weight: 4.5 kg (2026-12-01)')).toBeDefined()
  type('Weight (kg)', '4.75')
  type('Weighed on', '2026-12-20')
  click('Add weight')

  expect(await screen.findByText('Current weight: 4.75 kg (2026-12-20)')).toBeDefined()
  const history = screen.getByRole('table', { name: 'Weight history' })
  expect(within(history).getAllByRole('row')).toHaveLength(4)
  expect(writes(fetchMock)).toEqual([['POST', '/api/pets/7/weights', { kilograms: 4.75, measuredOn: '2026-12-20' }]])
})

it('transfers a pet to another owner as its own action', async () => {
  const moved = { ...milo, owner: { id: 4, fullName: 'Dato Brown', isArchived: false } }
  const fetchMock = stubBackend({ 'POST /api/pets/7/transfer': { status: 200, body: moved } })

  open('#/pets/7')
  await screen.findByRole('option', { name: 'Dato Brown (555 0111)' })
  expect(screen.queryByRole('option', { name: 'Nino Green (555 0100)' })).toBeNull()
  type('New owner', '4')
  click('Transfer')

  expect(await screen.findByText('Milo now belongs to Dato Brown.')).toBeDefined()
  expect(screen.getByRole('link', { name: 'Dato Brown' })).toBeDefined()
  expect(writes(fetchMock)).toEqual([['POST', '/api/pets/7/transfer', { ownerId: 4 }]])
})

it('archives a pet, which makes the card read-only, and restores it', async () => {
  const fetchMock = stubBackend({
    'DELETE /api/pets/7': { status: 200, body: { ...milo, archivedAt: '2026-12-28T10:00:00Z' } },
    'POST /api/pets/7/restore': { status: 200, body: milo },
  })

  open('#/pets/7')
  await screen.findByDisplayValue('Milo')
  click('Archive')

  expect(await screen.findByText('The pet was archived.')).toBeDefined()
  expect(screen.getByLabelText('Name').matches(':disabled')).toBe(true)
  expect(screen.queryByRole('button', { name: 'Save' })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Add weight' })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Transfer' })).toBeNull()
  expect(screen.getByRole('table', { name: 'Weight history' })).toBeDefined()

  click('Restore')

  expect(await screen.findByRole('button', { name: 'Add weight' })).toBeDefined()
  expect(writes(fetchMock).map(([method, url]) => `${method} ${url}`)).toEqual([
    'DELETE /api/pets/7',
    'POST /api/pets/7/restore',
  ])
})

it('shows why the server refuses a change', async () => {
  stubBackend({
    'POST /api/pets/7/weights': {
      status: 400,
      body: { errors: { MeasuredOn: ['The weighing date cannot be before the date of birth.'] } },
    },
  })

  open('#/pets/7')
  await screen.findByText('Current weight: 4.5 kg (2026-12-01)')
  type('Weight (kg)', '4')
  click('Add weight')

  expect((await screen.findByRole('alert')).textContent).toBe('The weighing date cannot be before the date of birth.')
})

it('offers a veterinarian no registration screen', async () => {
  const fetchMock = stubBackend({
    'GET /api/auth/me': { status: 200, body: { userName: 'kim', fullName: 'Kim Lee', role: 'Veterinarian' } },
  })

  open('#/owners/3/new-pet')

  expect((await screen.findByRole('alert')).textContent).toBe('You do not have access to this page.')
  expect(fetchMock.mock.calls.map(([url]) => url).filter((url) => url.startsWith('/api/pets'))).toEqual([])
})
