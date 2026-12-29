import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import App from './App'
import type { Appointment } from './appointments'

const payment = { id: 9, amount: 20, paidOn: '2030-01-02', reversesPaymentId: null, reason: null, recordedBy: 'Sam' }

const visit: Appointment = {
  id: 5,
  startsAt: '2030-01-02T10:00:00',
  status: 'Ready',
  complaint: 'Limping',
  petId: 7,
  petName: 'Milo',
  ownerId: 3,
  ownerName: 'Nino Green',
  administratorName: 'Sam Reed',
  doctorId: 2,
  doctorName: 'Kim Lee',
  anamnesis: null,
  diagnosis: null,
  examinationNotes: null,
  cancellationReason: null,
  hasStarted: true,
  items: [{ id: 1, name: 'Exam', quantity: 1, unitPrice: 20, amount: 20, performerName: 'Kim Lee' }],
  prescriptions: [{ id: 4, medicationId: 8, medicationName: 'Drug', dosage: '1', frequency: 'daily', durationDays: 2 }],
  payments: [payment],
  attachments: [{ id: 6, fileName: 'blood.pdf' }],
  correctionNotes: [],
  durationMinutes: 30,
  doctorAvailable: true,
  assignedToViewer: false,
  total: 20,
  paid: 20,
  balance: 0,
}

function stubBackend(replies: Record<string, unknown>, role = 'Administrator') {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const all: Record<string, unknown> = {
      'GET /api/health': 'Healthy',
      'GET /api/auth/me': { userName: 'u', fullName: 'User', role },
      'GET /api/auth/csrf-token': { token: 't' },
      'GET /api/employees/doctors': [],
      'GET /api/employees': [{ id: 2, fullName: 'Kim Lee', isActive: true }],
      'GET /api/services': [{ id: 1, name: 'Exam', isActive: true }],
      'GET /api/medications': [{ id: 8, name: 'Drug', isActive: true }],
      ...replies,
    }
    const key = `${init?.method ?? 'GET'} ${url}`
    return new Response(JSON.stringify(all[key] ?? {}), { status: key in all ? 200 : 599 })
  })
  vi.stubGlobal('fetch', fetchMock)
  vi.stubGlobal('confirm', () => true)
  return fetchMock
}

const writes = (fetchMock: ReturnType<typeof stubBackend>) =>
  fetchMock.mock.calls
    .filter(([, init]) => init?.method)
    .map(([url, init]) => [init!.method, url, typeof init!.body === 'string' ? JSON.parse(init!.body) : init!.body])

function open(route: string) {
  window.location.hash = route
  render(<App />)
}

const type = (label: string | RegExp, value: string) =>
  fireEvent.change(screen.getByLabelText(label), { target: { value } })
const click = async (name: string) => fireEvent.click(await screen.findByRole('button', { name }))

async function sentAfter(fetchMock: ReturnType<typeof stubBackend>) {
  await waitFor(() => expect(writes(fetchMock).length).toBeGreaterThan(0))
  return writes(fetchMock)[0]
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  window.location.hash = ''
})

it('reverses a payment with a reason', async () => {
  const fetchMock = stubBackend({ 'GET /api/appointments/5': visit, 'POST /api/appointments/5/payments/9/reversal': visit })
  open('#/appointments/5')
  await screen.findByRole('button', { name: 'Reverse' })
  type('Reason for reversal', 'typo')
  await click('Reverse')

  expect(await sentAfter(fetchMock)).toEqual(['POST', '/api/appointments/5/payments/9/reversal', { reason: 'typo' }])
})

it('records a payment of the balance', async () => {
  const due = { ...visit, payments: [], balance: 20 }
  const fetchMock = stubBackend({ 'GET /api/appointments/5': due, 'POST /api/appointments/5/payments': visit })
  open('#/appointments/5')
  await screen.findByRole('button', { name: 'Record payment' })
  type('Amount', '20')
  await click('Record payment')

  expect((await sentAfter(fetchMock))[2]).toEqual({ amount: 20 })
})

it('adds a correction note to a closed appointment', async () => {
  const closed = { ...visit, status: 'Closed' }
  const fetchMock = stubBackend({ 'GET /api/appointments/5': closed, 'POST /api/appointments/5/correction-notes': closed })
  open('#/appointments/5')
  await screen.findByRole('button', { name: 'Add note' })
  fireEvent.change(screen.getByRole('textbox', { name: 'Correction note' }), { target: { value: 'Wrong amount' } })
  await click('Add note')

  expect((await sentAfter(fetchMock))[2]).toEqual({ text: 'Wrong amount' })
  expect(screen.queryByRole('button', { name: 'Reverse' })).toBeNull()
})

it('cancels a started visit with a reason, and rolls back', async () => {
  const started = { ...visit, status: 'InProgress' }
  const fetchMock = stubBackend({
    'GET /api/appointments/5': started,
    'POST /api/appointments/5/transitions': started,
    'POST /api/appointments/5/rollback': started,
  })
  open('#/appointments/5')
  await screen.findByRole('button', { name: 'Cancel appointment' })
  type('Cancellation reason', 'mistake')
  await click('Cancel appointment')
  await click('Roll back one step')

  await waitFor(() => expect(writes(fetchMock)).toHaveLength(2))
  expect(writes(fetchMock)[0][2]).toEqual({ to: 'Cancelled', reason: 'mistake' })
  expect(writes(fetchMock)[1][1]).toBe('/api/appointments/5/rollback')
})

it('adds an item with a performer and changes a quantity', async () => {
  const treating = { ...visit, status: 'InProgress', payments: [] }
  const fetchMock = stubBackend({
    'GET /api/appointments/5': treating,
    'POST /api/appointments/5/items': treating,
    'PUT /api/appointments/5/items/1': treating,
  })
  open('#/appointments/5')
  await screen.findByRole('option', { name: 'Kim Lee' })
  type('Item', 'serviceId:1')
  type('Performer', '2')
  await click('Add item')
  type('New quantity of Exam', '3')
  await click('Update')

  await waitFor(() => expect(writes(fetchMock)).toHaveLength(2))
  expect(writes(fetchMock)[0][2]).toEqual({ serviceId: 1, quantity: 1, performerId: 2 })
  expect(writes(fetchMock)[1][2]).toEqual({ quantity: 3 })
})

it('lets the assigned veterinarian edit a prescription and see no money', async () => {
  const mine = { ...visit, status: 'InProgress', assignedToViewer: true, total: null, balance: null, payments: [] }
  const fetchMock = stubBackend(
    { 'GET /api/appointments/5': mine, 'PUT /api/appointments/5/prescriptions/4': mine },
    'Veterinarian',
  )
  open('#/appointments/5')
  await click('Edit Drug prescription')
  type('Dosage', '2')
  await click('Save prescription')

  expect((await sentAfter(fetchMock))[2]).toMatchObject({ medicationId: 8, dosage: '2', durationDays: 2 })
  expect(screen.queryByRole('heading', { name: 'Payments' })).toBeNull()
})

it('offers no editing on a visit assigned to another veterinarian', async () => {
  stubBackend({ 'GET /api/appointments/5': { ...visit, status: 'InProgress' } }, 'Veterinarian')
  open('#/appointments/5')

  expect(await screen.findByRole('link', { name: 'blood.pdf' })).toBeDefined()
  expect(screen.queryByRole('button')?.textContent).toBe('Sign out')
  expect(screen.queryByLabelText(/Add a file/)).toBeNull()
})

it('uploads an attachment', async () => {
  const fetchMock = stubBackend({ 'GET /api/appointments/5': visit, 'POST /api/appointments/5/attachments': visit })
  open('#/appointments/5')
  const input = await screen.findByLabelText(/Add a file/)
  fireEvent.change(input, { target: { files: [new File(['x'], 'scan.png', { type: 'image/png' })] } })

  const [, url, body] = await sentAfter(fetchMock)
  expect(url).toBe('/api/appointments/5/attachments')
  expect(body).toBeInstanceOf(FormData)
})

it('books with a duration', async () => {
  const fetchMock = stubBackend({ 'POST /api/appointments': visit, 'GET /api/appointments/5': visit })
  open('#/pets/7/book')
  await screen.findByLabelText('Complaint')
  type('Date and time', '2030-01-02T10:00')
  type('Duration (minutes)', '45')
  type('Complaint', 'Cough')
  await click('Book')

  expect((await sentAfter(fetchMock))[2]).toMatchObject({ petId: 7, durationMinutes: 45, doctorId: null })
})

it('shows the invoice', async () => {
  stubBackend({ 'GET /api/appointments/5/invoice': visit })
  open('#/appointments/5/invoice')

  expect(await screen.findByText('Total: 20.00')).toBeDefined()
  expect(screen.getByRole('button', { name: 'Print' })).toBeDefined()
})

it('adds a service to the catalog', async () => {
  const fetchMock = stubBackend({ 'GET /api/services': [], 'POST /api/services': { id: 1 } })
  open('#/services')
  await screen.findByRole('button', { name: 'Add' })
  type('Code', 'X')
  type('Name', 'Exam')
  type('Duration (minutes)', '20')
  type('Price', '9.5')
  await click('Add')

  expect((await sentAfter(fetchMock))[2]).toEqual({
    code: 'X',
    name: 'Exam',
    durationMinutes: 20,
    price: 9.5,
    isVaccination: false,
  })
  await waitFor(() => expect((screen.getByLabelText('Name') as HTMLInputElement).value).toBe(''))
})

const catalog = [
  { id: 1, code: 'EX', name: 'Exam', durationMinutes: 20, price: 9.5, isVaccination: false, isActive: true },
  { id: 2, code: 'XR', name: 'X-ray', durationMinutes: 30, price: 40, isVaccination: false, isActive: false },
]

const value = (label: string) => (screen.getByLabelText(label) as HTMLInputElement).value

// The list is read again after a successful change, so a second read means the change was handled.
const reloaded = (fetchMock: ReturnType<typeof stubBackend>) =>
  waitFor(() => expect(fetchMock.mock.calls.filter(([url, init]) => url === '/api/services' && !init?.method)).toHaveLength(2))

it.each([
  ['another entry is deactivated', 0, 'Deactivate', '/api/services/1/deactivate', 1],
  ['another entry is activated', 1, 'Activate', '/api/services/2/activate', 0],
  ['the edited entry is deactivated', 0, 'Deactivate', '/api/services/1/deactivate', 0],
])('keeps the catalog edit in progress when %s', async (_, edited, toggle, url, other) => {
  const fetchMock = stubBackend({ 'GET /api/services': catalog, [`POST ${url}`]: catalog[other] })
  open('#/services')
  fireEvent.click((await screen.findAllByRole('button', { name: 'Edit' }))[edited])
  type('Name', 'Renamed')
  await click(toggle)
  await reloaded(fetchMock)

  expect(screen.getByRole('form', { name: 'Edit entry' })).toBeDefined()
  expect(value('Name')).toBe('Renamed')
})

it('keeps a half-typed new catalog entry when an entry is deactivated', async () => {
  const fetchMock = stubBackend({ 'GET /api/services': catalog, 'POST /api/services/1/deactivate': catalog[0] })
  open('#/services')
  await screen.findByRole('button', { name: 'Deactivate' })
  type('Code', 'US')
  type('Name', 'Ultrasound')
  await click('Deactivate')
  await reloaded(fetchMock)

  expect(value('Code')).toBe('US')
  expect(value('Name')).toBe('Ultrasound')
})

it('keeps the catalog form and shows the error when deactivating is refused', async () => {
  stubBackend({ 'GET /api/services': catalog })
  open('#/services')
  await screen.findByRole('button', { name: 'Deactivate' })
  type('Name', 'Ultrasound')
  await click('Deactivate')

  expect(await screen.findByRole('alert')).toBeDefined()
  expect(value('Name')).toBe('Ultrasound')
})

it('clears the catalog form after a saved edit', async () => {
  const fetchMock = stubBackend({ 'GET /api/services': catalog, 'PUT /api/services/1': catalog[0] })
  open('#/services')
  fireEvent.click((await screen.findAllByRole('button', { name: 'Edit' }))[0])
  await click('Save')
  await reloaded(fetchMock)

  expect(screen.getByRole('form', { name: 'New entry' })).toBeDefined()
  expect(value('Name')).toBe('')
})

it('searches and links the results', async () => {
  stubBackend({
    'GET /api/search?q=Mil': { owners: [], pets: [{ id: 7, name: 'Milo', chipNumber: null, ownerId: 3, ownerName: 'Nino' }] },
  })
  open('#/search')
  await screen.findByRole('button', { name: 'Search' })
  type(/Owner name/, 'Mil')
  await click('Search')

  expect((await screen.findByRole('link', { name: 'Milo' })).getAttribute('href')).toBe('#/pets/7')
})
