import { act, cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import App from './App'
import type { Appointment } from './appointments'
import History from './History'

const visit: Appointment = {
  id: 5,
  startsAt: '2030-01-02T10:00:00',
  status: 'Booking',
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
  hasStarted: false,
  items: [],
  prescriptions: [],
  payments: [],
  attachments: [],
  correctionNotes: [],
  durationMinutes: 30,
  doctorAvailable: true,
  assignedToViewer: false,
  total: 0,
  paid: 0,
  balance: 0,
}

function stubBackend(role: string, replies: Record<string, unknown>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const all: Record<string, unknown> = {
      'GET /api/health': 'Healthy',
      'GET /api/auth/me': { userName: 'u', fullName: 'User', role },
      'GET /api/auth/csrf-token': { token: 't' },
      'GET /api/employees/doctors': [{ id: 2, fullName: 'Kim Lee' }],
      'GET /api/services': [{ id: 1, name: 'Exam', isActive: true }],
      'GET /api/medications': [],
      ...replies,
    }
    const key = `${init?.method ?? 'GET'} ${url}`
    return new Response(JSON.stringify(all[key] ?? {}), { status: key in all ? 200 : 599 })
  })
  vi.stubGlobal('fetch', fetchMock)
  vi.stubGlobal('confirm', () => true)
  return fetchMock
}

const sent = (fetchMock: ReturnType<typeof stubBackend>) =>
  fetchMock.mock.calls.filter(([, init]) => init?.method).map(([url, init]) => [url, JSON.parse(init!.body as string)])

function open(route: string) {
  window.location.hash = route
  render(<App />)
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  window.location.hash = ''
})

it('lets an administrator check in and offers no clinical editing', async () => {
  const fetchMock = stubBackend('Administrator', {
    'GET /api/appointments/5': visit,
    'POST /api/appointments/5/transitions': { ...visit, status: 'CheckIn' },
  })

  open('#/appointments/5')
  fireEvent.click(await screen.findByRole('button', { name: 'Check in' }))

  expect(await screen.findByText('Status: CheckIn')).toBeDefined()
  expect(screen.queryByRole('button', { name: 'Save record' })).toBeNull()
  expect(sent(fetchMock)).toEqual([['/api/appointments/5/transitions', { to: 'CheckIn' }]])
})

it('lets a veterinarian save the clinical record', async () => {
  const treated = { ...visit, status: 'InProgress', hasStarted: true, assignedToViewer: true }
  const fetchMock = stubBackend('Veterinarian', {
    'GET /api/appointments/5': treated,
    'PUT /api/appointments/5/clinical': { ...treated, diagnosis: 'Sprain' },
  })

  open('#/appointments/5')
  fireEvent.change(await screen.findByLabelText('Diagnosis'), { target: { value: 'Sprain' } })
  fireEvent.click(screen.getByRole('button', { name: 'Save record' }))

  await vi.waitFor(() => expect(sent(fetchMock)).toHaveLength(1))
  expect(sent(fetchMock)[0][1]).toMatchObject({ complaint: 'Limping', diagnosis: 'Sprain' })
  expect(screen.queryByRole('button', { name: 'Cancel appointment' })).toBeNull()
  expect(screen.queryByText(/Total:|Balance:/)).toBeNull()
})

it('filters the appointment list by status', async () => {
  stubBackend('Administrator', {
    'GET /api/appointments': [visit],
    'GET /api/appointments?status=Closed': [],
  })

  open('#/appointments')
  expect(await screen.findByRole('link', { name: '2030-01-02 10:00' })).toBeDefined()
  fireEvent.change(screen.getByLabelText('Status'), { target: { value: 'Closed' } })

  expect(await screen.findByText('No appointments.')).toBeDefined()
})

/** Opens the list and keeps every filtered request waiting until the test answers it. */
async function openListHoldingFilters() {
  const fetchMock = stubBackend('Administrator', { 'GET /api/appointments': [visit] })
  const reply = fetchMock.getMockImplementation()!
  const waiting: ((response: Response) => void)[] = []
  fetchMock.mockImplementation((url, init) =>
    url.startsWith('/api/appointments?')
      ? new Promise<Response>((resolve) => waiting.push(resolve))
      : reply(url, init),
  )
  open('#/appointments')
  await screen.findByRole('link', { name: '2030-01-02 10:00' })
  return waiting
}

const rowLinks = () => screen.queryAllByRole('link', { name: /^2030-/ }).map((link) => link.textContent)
const closedVisit = { ...visit, id: 6, startsAt: '2030-02-03T09:00:00', status: 'Closed' }
const failure = 'The request failed. Try again.'

it('shows loading, and no rows or empty message, until the first request is answered', async () => {
  const fetchMock = stubBackend('Administrator', {})
  const reply = fetchMock.getMockImplementation()!
  const waiting: ((response: Response) => void)[] = []
  fetchMock.mockImplementation((url, init) =>
    url === '/api/appointments' ? new Promise<Response>((resolve) => waiting.push(resolve)) : reply(url, init),
  )

  open('#/appointments')

  expect(await screen.findByText('Loading...')).toBeDefined()
  expect(rowLinks()).toEqual([])
  expect(screen.queryByText('No appointments.')).toBeNull()

  await answer(waiting[0], [])
  expect(screen.getByText('No appointments.')).toBeDefined()
  expect(screen.queryByText('Loading...')).toBeNull()
})

it('shows no earlier rows while the selected filter is loading', async () => {
  const waiting = await openListHoldingFilters()

  change('Status', 'Closed')

  expect(rowLinks()).toEqual([])
  expect(screen.getByText('Loading...')).toBeDefined()
  expect(screen.queryByText('No appointments.')).toBeNull()

  await answer(waiting[0], [closedVisit])
  expect(rowLinks()).toEqual(['2030-02-03 09:00'])
  expect(screen.queryByText('Loading...')).toBeNull()
})

it.each([
  ['refused', (resolve: (response: Response) => void) => answer(resolve, { title: 'Not now.' }, 409), 'Not now.'],
  [
    'broken off',
    // A body that cannot be read fails the request, as an aborted one does.
    async (resolve: (response: Response) => void) => {
      resolve(new Response('', { status: 200 }))
      await settle()
    },
    failure,
  ],
])('shows only the error when the filtered request is %s, and clears it on success', async (_, fail, message) => {
  const waiting = await openListHoldingFilters()

  change('Status', 'Closed')
  await fail(waiting[0])

  expect(screen.getByText(message)).toBeDefined()
  expect(rowLinks()).toEqual([])
  expect(screen.queryByText('No appointments.')).toBeNull()
  expect(screen.queryByText('Loading...')).toBeNull()

  change('Status', 'Paid')
  expect(screen.queryByText(message)).toBeNull()
  expect(screen.getByText('Loading...')).toBeDefined()

  await answer(waiting[1], [closedVisit])
  expect(rowLinks()).toEqual(['2030-02-03 09:00'])
  expect(screen.queryByText(message)).toBeNull()
  expect(screen.queryByText('Loading...')).toBeNull()
})

it('keeps the result of the later filter when an earlier request answers late', async () => {
  const waiting = await openListHoldingFilters()

  change('Status', 'Closed')
  change('Status', 'Paid')
  await answer(waiting[1], [])
  await answer(waiting[0], [closedVisit])

  expect(screen.getByText('No appointments.')).toBeDefined()
  expect(rowLinks()).toEqual([])
  expect(screen.queryByText('Loading...')).toBeNull()
})

it('returns to sign-in when the session has ended on a filtered request', async () => {
  const waiting = await openListHoldingFilters()

  change('Status', 'Closed')
  await answer(waiting[0], {}, 401)

  expect(await screen.findByRole('button', { name: 'Sign in' })).toBeDefined()
})

it('lets an administrator start a booking from the appointment list', async () => {
  stubBackend('Administrator', {
    'GET /api/appointments': [],
    'GET /api/search?q=Milo': { owners: [], pets: [{ id: 7, name: 'Milo', chipNumber: null, ownerName: 'Nino Green' }] },
  })

  open('#/appointments')
  fireEvent.click(await screen.findByRole('link', { name: 'Book appointment' }))
  fireEvent.change(await screen.findByLabelText('Pet name or chip number'), { target: { value: 'Milo' } })
  fireEvent.click(screen.getByRole('button', { name: 'Find pet' }))

  expect((await screen.findByRole('link', { name: 'Milo' })).getAttribute('href')).toBe('#/pets/7/book')
})

it('offers a veterinarian no booking button', async () => {
  stubBackend('Veterinarian', { 'GET /api/appointments': [] })

  open('#/appointments')

  expect(await screen.findByText('No appointments.')).toBeDefined()
  expect(screen.queryByRole('link', { name: 'Book appointment' })).toBeNull()
})

it('sends nothing when an important change is not confirmed', async () => {
  const fetchMock = stubBackend('Administrator', { 'GET /api/appointments/5': { ...visit, status: 'Paid' } })
  const confirm = vi.fn(() => false)
  vi.stubGlobal('confirm', confirm)

  open('#/appointments/5')
  fireEvent.click(await screen.findByRole('button', { name: 'Close' }))
  fireEvent.click(screen.getByRole('button', { name: 'Roll back one step' }))

  expect(confirm).toHaveBeenCalledTimes(2)
  expect(fetchMock.mock.calls.filter(([, init]) => init?.method)).toEqual([])
})

it('tells an administrator who takes the next step and why forms are unavailable', async () => {
  stubBackend('Administrator', { 'GET /api/appointments/5': { ...visit, status: 'CheckIn' } })

  open('#/appointments/5')

  const next = 'Next step (Start treatment) is taken by the assigned veterinarian (Kim Lee).'
  expect(await screen.findByText((_, element) => element?.tagName === 'P' && element.textContent === next)).toBeDefined()
  expect(screen.getByText('Items are added while the visit is InProgress or OnHold.')).toBeDefined()
  expect(screen.getByText('Payments are recorded when the appointment is Ready.')).toBeDefined()
})

it('shows an administrator the total, the amount paid and the balance', async () => {
  stubBackend('Administrator', {
    'GET /api/appointments/5': { ...visit, status: 'Ready', total: 50, paid: 20, balance: 30 },
  })

  open('#/appointments/5')

  const line = (text: string) => (_: string, element: Element | null) =>
    element?.tagName === 'P' && element.textContent === text
  expect(await screen.findByText(line('Appointment total: 50.00'))).toBeDefined()
  expect(screen.getByText(line('Amount paid: 20.00'))).toBeDefined()
  expect(screen.getByText(line('Balance: 30.00'))).toBeDefined()
})

/** Keeps every POST waiting, so that a second submission arrives while the first is still pending. */
function holdPosts(fetchMock: ReturnType<typeof stubBackend>) {
  const waiting: ((response: Response) => void)[] = []
  const reply = fetchMock.getMockImplementation()!
  fetchMock.mockImplementation((url, init) =>
    init?.method === 'POST' ? new Promise<Response>((resolve) => waiting.push(resolve)) : reply(url, init),
  )
  const posts = () => fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST').length
  return { waiting, posts }
}

/** Lets everything already started finish, so that a wrongly sent second request is counted. */
const settle = () => act(() => new Promise<void>((resolve) => setTimeout(resolve)))

/** Both events are dispatched before React renders again. */
function twice(event: () => void) {
  act(() => {
    event()
    event()
  })
}

const answer = async (resolve: (response: Response) => void, body: unknown, status = 200) => {
  resolve(new Response(JSON.stringify(body), { status }))
  await settle()
}

const change = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } })

const treated: Appointment = { ...visit, status: 'InProgress', hasStarted: true, assignedToViewer: true }

it('books one appointment when Book is submitted again while the request is pending', async () => {
  const { waiting, posts } = holdPosts(stubBackend('Administrator', {}))

  open('#/pets/7/book')
  const button = await screen.findByRole('button', { name: 'Book' })
  change('Date and time', '2030-01-02T10:00')
  change('Complaint', 'Limping')

  twice(() => fireEvent.click(button))
  await settle()
  fireEvent.submit(button.closest('form')!) // Enter in a field submits the form.
  await settle()
  expect(posts()).toBe(1)

  await answer(waiting[0], { title: 'The time is taken.' }, 409)
  expect(screen.getByText('The time is taken.')).toBeDefined()
  fireEvent.click(button)
  await settle()
  expect(posts()).toBe(2)
})

it('adds one item when the form is submitted again while the request is pending', async () => {
  const { waiting, posts } = holdPosts(stubBackend('Veterinarian', { 'GET /api/appointments/5': treated }))

  open('#/appointments/5')
  await screen.findByRole('option', { name: 'Exam' })
  change('Item', 'serviceId:1')
  const form = screen.getByRole('form', { name: 'Add item' })
  const button = screen.getByRole('button', { name: 'Add item' })

  twice(() => fireEvent.submit(form)) // Enter in a field submits the form.
  await settle()
  fireEvent.click(button)
  await settle()
  expect(posts()).toBe(1)

  await answer(waiting[0], treated)
  fireEvent.click(button)
  await settle()
  expect(posts()).toBe(2)

  // A request that fails does not leave the form stuck either.
  await answer(waiting[1], { title: 'Not now.' }, 409)
  fireEvent.click(button)
  await settle()
  expect(posts()).toBe(3)
})

it('adds one prescription when the form is submitted again while the request is pending', async () => {
  const { waiting, posts } = holdPosts(
    stubBackend('Veterinarian', {
      'GET /api/appointments/5': treated,
      'GET /api/medications': [{ id: 8, name: 'Drug', isActive: true }],
    }),
  )

  open('#/appointments/5')
  await screen.findAllByRole('option', { name: 'Drug' }) // Listed for items and for prescriptions.
  const fill = () => {
    change('Drug', '8')
    change('Dosage', '1 tablet')
    change('Frequency', 'daily')
    change('Course (days)', '3')
  }
  fill()
  const form = screen.getByRole('form', { name: 'Prescribe' })
  const button = screen.getByRole('button', { name: 'Prescribe' })

  twice(() => fireEvent.click(button))
  await settle()
  fireEvent.submit(form) // Enter in a field submits the form.
  await settle()
  expect(posts()).toBe(1)

  await answer(waiting[0], { title: 'Not now.' }, 409)
  fireEvent.click(button)
  await settle()
  expect(posts()).toBe(2)

  await answer(waiting[1], treated)
  fill()
  fireEvent.click(button)
  await settle()
  expect(posts()).toBe(3)
})

const prescribed = (id: number, medicationId: number, medicationName: string) => ({
  id,
  medicationId,
  medicationName,
  dosage: '1 tablet',
  frequency: 'daily',
  durationDays: 3,
})

const withDeactivated = {
  ...treated,
  prescriptions: [prescribed(4, 8, 'Old drug'), prescribed(5, 9, 'Drug'), prescribed(6, 10, 'Other old drug')],
}

const catalogWithDeactivated = [
  { id: 8, name: 'Old drug', isActive: false },
  { id: 9, name: 'Drug', isActive: true },
  { id: 10, name: 'Other old drug', isActive: false },
]

/** The names offered by one select of the visit page, without the empty choice. */
const offered = (label: string) =>
  Array.from((screen.getByLabelText(label) as HTMLSelectElement).options, (option) => option.text).slice(1)

it('saves an edited prescription that keeps its deactivated medication', async () => {
  const fetchMock = stubBackend('Veterinarian', {
    'GET /api/appointments/5': withDeactivated,
    'GET /api/medications': catalogWithDeactivated,
    'PUT /api/appointments/5/prescriptions/4': withDeactivated,
  })

  open('#/appointments/5')
  await screen.findAllByRole('option', { name: 'Drug' })
  fireEvent.click(screen.getByRole('button', { name: 'Edit Old drug prescription' }))
  change('Dosage', '2 tablets')
  fireEvent.click(screen.getByRole('button', { name: 'Save prescription' }))
  await settle()

  expect(sent(fetchMock)).toEqual([
    [
      '/api/appointments/5/prescriptions/4',
      { medicationId: 8, dosage: '2 tablets', frequency: 'daily', durationDays: 3 },
    ],
  ])
})

it('offers a deactivated medication only while editing the prescription that has it', async () => {
  stubBackend('Veterinarian', {
    'GET /api/appointments/5': withDeactivated,
    'GET /api/medications': catalogWithDeactivated,
  })

  open('#/appointments/5')
  await screen.findAllByRole('option', { name: 'Drug' })
  expect(offered('Drug')).toEqual(['Drug']) // A new prescription.

  fireEvent.click(screen.getByRole('button', { name: 'Edit Old drug prescription' }))
  expect(offered('Drug')).toEqual(['Old drug (deactivated)', 'Drug'])
  expect((screen.getByLabelText('Drug') as HTMLSelectElement).value).toBe('8')
  change('Drug', '9') // The own medication stays offered, so the switch can be undone.
  expect(offered('Drug')).toEqual(['Old drug (deactivated)', 'Drug'])
  expect(offered('Item')).toEqual(['Exam', 'Drug'])

  fireEvent.click(screen.getByRole('button', { name: 'Edit Other old drug prescription' }))
  expect(offered('Drug')).toEqual(['Drug', 'Other old drug (deactivated)'])

  fireEvent.click(screen.getByRole('button', { name: 'Edit Drug prescription' }))
  expect(offered('Drug')).toEqual(['Drug'])

  fireEvent.click(screen.getByRole('button', { name: 'Edit Old drug prescription' }))
  fireEvent.click(screen.getByRole('button', { name: 'Cancel edit' }))
  expect(offered('Drug')).toEqual(['Drug'])
})

it('shows dosage and course of past prescriptions in the history', async () => {
  const prescription = { id: 4, medicationId: 8, medicationName: 'Drug', dosage: '1 tablet', frequency: 'daily', durationDays: 3 }
  stubBackend('Veterinarian', { 'GET /api/pets/7/history': [{ ...visit, prescriptions: [prescription] }] })

  render(<History url="/api/pets/7/history" onSessionEnded={() => {}} />)

  const text = 'Prescribed: Drug (1 tablet, daily, 3 days).'
  expect(
    await screen.findByText((_, element) => element?.tagName === 'SPAN' && element.textContent === text),
  ).toBeDefined()
})

/** A visit whose doctor, Ray Poe, has been deactivated and so is not among the listed doctors. */
const inactiveDoctor: Appointment = { ...visit, doctorId: 9, doctorName: 'Ray Poe', doctorAvailable: false }

const chosenDoctor = () => {
  const select = screen.getByLabelText('Doctor') as HTMLSelectElement
  return select.selectedOptions[0].text
}

it.each([
  ['Booking', 'Save booking'],
  ['CheckIn', 'Assign doctor'],
])('shows the assigned doctor who cannot treat in the %s form until another is saved', async (status, button) => {
  const url = status === 'Booking' ? '/api/appointments/5' : '/api/appointments/5/doctor'
  const fetchMock = stubBackend('Administrator', {
    'GET /api/appointments/5': { ...inactiveDoctor, status },
    [`PUT ${url}`]: { ...visit, status },
  })

  open('#/appointments/5')
  await screen.findByRole('option', { name: 'Kim Lee' })
  expect(chosenDoctor()).toBe('Ray Poe (can no longer treat)')
  change('Doctor', '2') // The assigned doctor stays offered, so the switch can be undone.
  expect(offered('Doctor')).toEqual(['Ray Poe (can no longer treat)', 'Kim Lee'])
  fireEvent.click(screen.getByRole('button', { name: button }))

  await vi.waitFor(() => expect(offered('Doctor')).toEqual(['Kim Lee']))
  expect(chosenDoctor()).toBe('Kim Lee')
  expect(sent(fetchMock)[0]).toMatchObject([url, { doctorId: 2 }])
})

it('sends the assigned doctor who cannot treat unchanged and shows the refusal', async () => {
  const fetchMock = stubBackend('Administrator', { 'GET /api/appointments/5': inactiveDoctor })
  const reply = fetchMock.getMockImplementation()!
  const refusal = 'The doctor must be an active veterinarian.'
  fetchMock.mockImplementation(async (url, init) =>
    init?.method === 'PUT' ? new Response(JSON.stringify({ title: refusal }), { status: 400 }) : reply(url, init),
  )

  open('#/appointments/5')
  await screen.findByRole('option', { name: 'Kim Lee' })
  fireEvent.click(screen.getByRole('button', { name: 'Save booking' }))

  expect(await screen.findByText(refusal)).toBeDefined()
  expect(sent(fetchMock)[0][1]).toMatchObject({ doctorId: 9 })
  expect(chosenDoctor()).toBe('Ray Poe (can no longer treat)')
})

it('offers a doctor who cannot treat only on the appointment assigned to them', async () => {
  stubBackend('Administrator', {
    'GET /api/appointments': [inactiveDoctor],
    'GET /api/appointments/5': inactiveDoctor,
    'GET /api/appointments/6': { ...visit, id: 6 },
  })

  open('#/appointments/5')
  expect(await screen.findByRole('option', { name: 'Ray Poe (can no longer treat)' })).toBeDefined()

  for (const [route, label] of [
    ['#/appointments/6', 'Doctor'],
    ['#/pets/7/book', 'Doctor'],
    ['#/appointments', 'Doctor filter'],
  ]) {
    cleanup()
    open(route)
    await screen.findByRole('option', { name: 'Kim Lee' })
    expect(offered(label)).toEqual(['Kim Lee'])
  }
})

it.each(['Paid', 'Closed', 'Cancelled'])(
  'offers no doctor assignment on a %s appointment whose doctor cannot treat',
  async (status) => {
    stubBackend('Administrator', { 'GET /api/appointments/5': { ...visit, status, doctorAvailable: false } })

    open('#/appointments/5')

    expect(await screen.findByText(`Status: ${status}`)).toBeDefined()
    expect(screen.queryByText(/Assign another/)).toBeNull()
    expect(screen.queryByRole('button', { name: 'Assign doctor' })).toBeNull()
  },
)

it.each(['InProgress', 'OnHold', 'Ready'])(
  'offers doctor assignment on a %s appointment only when the doctor cannot treat',
  async (status) => {
    const treated = { ...visit, status, hasStarted: true }
    stubBackend('Administrator', { 'GET /api/appointments/5': { ...treated, doctorAvailable: false } })
    open('#/appointments/5')

    expect(await screen.findByRole('button', { name: 'Assign doctor' })).toBeDefined()
    expect(screen.getByText(/Assign another/)).toBeDefined()

    cleanup()
    stubBackend('Administrator', { 'GET /api/appointments/5': treated })
    open('#/appointments/5')

    expect(await screen.findByText(`Status: ${status}`)).toBeDefined()
    expect(screen.queryByText(/Assign another/)).toBeNull()
    expect(screen.queryByRole('button', { name: 'Assign doctor' })).toBeNull()
  },
)
