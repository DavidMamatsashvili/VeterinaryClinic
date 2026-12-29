// End-to-end check of a visit's life: headless Edge -> Vite -> API -> a throwaway SQL Server database.
// Run with "npm run e2e". Needs Windows, Microsoft Edge (or EDGE_PATH), SQL Server and ports 5080, 5173, 9333.
import { spawn, spawnSync } from 'node:child_process'
import { randomUUID } from 'node:crypto'
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { connect as openPort } from 'node:net'
import { tmpdir } from 'node:os'
import path from 'node:path'

// A server already on one of these ports would be tested instead of the throwaway one.
for (const port of [5080, 5173, 9333]) {
  for (const host of ['127.0.0.1', '::1']) {
    const busy = await new Promise((resolve) => {
      const socket = openPort({ port, host }, () => {
        socket.destroy()
        resolve(true)
      })
      socket.once('error', () => resolve(false))
    })
    if (busy) {
      console.error(`Port ${port} is in use. Stop that server and run "npm run e2e" again.`)
      process.exit(1)
    }
  }
}

const root = path.resolve(import.meta.dirname, '..', '..')
const backend = path.join(root, 'backend')
const project = path.join(backend, 'src', 'VeterinaryClinic.Api')
const out = mkdtempSync(path.join(tmpdir(), 'vc-e2e-'))
const database = `VeterinaryClinic_E2E_${randomUUID().replaceAll('-', '')}`
const password = `pw-${randomUUID()}`
const env = {
  ...process.env,
  ASPNETCORE_ENVIRONMENT: 'Development',
  ConnectionStrings__DefaultConnection: `Server=${process.env.E2E_SQL_SERVER ?? '.\\SQLEXPRESS'};Database=${database};Trusted_Connection=True;TrustServerCertificate=True`,
  FirstAdministrator__UserName: 'e2e.admin',
  FirstAdministrator__Password: password,
  FirstAdministrator__FullName: 'E2E Administrator',
  Storage__Path: path.join(out, 'files'),
}
const processes = []
let serverOutput = ''

function start(command, args, cwd) {
  const child = spawn(command, args, { cwd, env })
  child.stdout?.on('data', (d) => (serverOutput += d))
  child.stderr?.on('data', (d) => (serverOutput += d))
  processes.push(child)
}

function dotnet(...args) {
  const run = spawnSync('dotnet', args, { cwd: backend, env, encoding: 'utf8' })
  if (run.status !== 0) throw new Error(run.stdout + run.stderr)
}

const ef = (...args) => dotnet('ef', 'database', ...args, '--project', 'src/VeterinaryClinic.Api')
const sleep = (ms) => new Promise((r) => setTimeout(r, ms))

async function until(check, what, timeout = 20000) {
  const end = Date.now() + timeout
  while (Date.now() < end) {
    try {
      if (await check()) return
    } catch {
      // Not ready yet.
    }
    await sleep(100)
  }
  throw new Error(`Timed out: ${what}`)
}

const results = []
function check(name, ok) {
  results.push(ok)
  console.log(`${ok ? 'PASS' : 'FAIL'} ${name}`)
}

async function connect(url) {
  const socket = new WebSocket(url)
  await new Promise((resolve, reject) => {
    socket.onopen = resolve
    socket.onerror = reject
  })
  let id = 0
  const waiting = new Map()
  socket.onmessage = ({ data }) => {
    const message = JSON.parse(data)
    waiting.get(message.id)?.(message)
    waiting.delete(message.id)
  }
  return (method, params = {}, sessionId) =>
    new Promise((resolve, reject) => {
      const mine = ++id
      waiting.set(mine, (m) => (m.error ? reject(new Error(m.error.message)) : resolve(m.result)))
      socket.send(JSON.stringify({ id: mine, method, params, sessionId }))
    })
}

const helpers = `
  window.confirm = () => true
  window.byLabel = (text) => [...document.querySelectorAll('label')].find((l) => l.textContent.trim().startsWith(text))?.querySelector('input,select,textarea')
  window.button = (name) => [...document.querySelectorAll('button')].find((b) => b.textContent === name)
  window.link = (name) => [...document.querySelectorAll('a')].find((a) => a.textContent.startsWith(name))
  window.set = (label, value) => {
    const element = byLabel(label)
    Object.getOwnPropertyDescriptor(Object.getPrototypeOf(element), 'value').set.call(element, value)
    element.dispatchEvent(new Event('input', { bubbles: true }))
    element.dispatchEvent(new Event('change', { bubbles: true }))
  }
  window.choose = (label, text) => set(label, [...byLabel(label).options].find((o) => o.textContent.startsWith(text)).value)
`

/** A browser with its own cookies. */
async function newPage(send) {
  const { browserContextId } = await send('Target.createBrowserContext')
  const { targetId } = await send('Target.createTarget', { url: 'about:blank', browserContextId })
  const { sessionId } = await send('Target.attachToTarget', { targetId, flatten: true })
  await send('Page.enable', {}, sessionId)
  await send('Page.addScriptToEvaluateOnNewDocument', { source: helpers }, sessionId)

  const run = async (expression) => {
    const { result, exceptionDetails } = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }, sessionId)
    if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? expression)
    return result.value
  }
  const wait = (expression) => until(() => run(expression), expression)
  const click = async (expression) => {
    await wait(`!!(${expression}) && !(${expression}).disabled`)
    await run(`(${expression}).click()`)
  }
  const fill = async (values) => {
    for (const [label, value] of Object.entries(values)) {
      await wait(`!!byLabel(${JSON.stringify(label)})`)
      await run(`set(${JSON.stringify(label)}, ${JSON.stringify(value)})`)
    }
  }
  const choose = async (label, text) => {
    await wait(`[...(byLabel(${JSON.stringify(label)})?.options ?? [])].some((o) => o.textContent.startsWith(${JSON.stringify(text)}))`)
    await run(`choose(${JSON.stringify(label)}, ${JSON.stringify(text)})`)
  }
  const text = (needle) => until(() => run(`document.body.innerText.includes(${JSON.stringify(needle)})`), `text "${needle}"`)

  return {
    run, click, fill, choose, text, wait,
    async go(hash = '') {
      await send('Page.navigate', { url: `http://localhost:5173/${hash}` }, sessionId)
      await sleep(300)
    },
    async signIn(userName) {
      await fill({ 'User name': userName, Password: password })
      await click(`button('Sign in')`)
      await text('Signed in as')
    },
    async upload(label, file) {
      await wait(`!!byLabel(${JSON.stringify(label)})`)
      const { result } = await send('Runtime.evaluate', { expression: `byLabel(${JSON.stringify(label)})` }, sessionId)
      await send('DOM.enable', {}, sessionId)
      await send('DOM.setFileInputFiles', { files: [file], objectId: result.objectId }, sessionId)
    },
  }
}

try {
  const png = path.join(out, 'photo.png')
  writeFileSync(png, Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64'))
  dotnet('build', 'src/VeterinaryClinic.Api')
  ef('update')
  start('dotnet', ['bin/Debug/net10.0/VeterinaryClinic.Api.dll', '--urls', 'http://localhost:5080'], project)
  start(process.execPath, ['node_modules/vite/bin/vite.js', '--port', '5173', '--strictPort'], path.join(root, 'frontend'))
  await until(async () => (await fetch('http://localhost:5173/api/health')).ok, 'servers', 40000)
  processes.push(spawn(process.env.EDGE_PATH ?? 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', [
    '--headless=new', '--remote-debugging-port=9333', `--user-data-dir=${path.join(out, 'edge-profile')}`, '--no-first-run', 'about:blank',
  ]))
  let endpoint
  await until(async () => (endpoint = (await (await fetch('http://localhost:9333/json/version')).json()).webSocketDebuggerUrl), 'Edge')
  const send = await connect(endpoint)

  const admin = await newPage(send)
  await admin.go()
  await admin.signIn('e2e.admin')

  await admin.go('#/employees/new')
  await admin.fill({ 'Full name': 'Vera Vet', 'User name': 'vera', Password: password, 'Confirm password': password })
  await admin.click(`button('Create employee')`)
  await admin.text('Vera Vet')

  await admin.go('#/services')
  await admin.fill({ Code: 'VAC', Name: 'Rabies shot', 'Duration (minutes)': '15', Price: '40' })
  await admin.click(`byLabel('Vaccination')`)
  await admin.click(`button('Add')`)
  await admin.text('Rabies shot')
  await admin.go('#/medications')
  await admin.fill({ SKU: 'AMX', Name: 'Amoxicillin', 'Dosage form': 'tablet', 'Purchase price': '1', 'Sale price': '2.50' })
  await admin.click(`button('Add')`)
  await admin.text('Amoxicillin')
  check('catalogs are managed', true)

  await admin.go('#/owners/new')
  await admin.fill({ 'Full name': 'Nino Green', Phone: '555 0100' })
  await admin.click(`button('Create owner')`)
  await admin.click(`link('Register pet')`)
  await admin.fill({ Name: 'Milo' })
  await admin.click(`button('Register pet')`)
  await admin.text('Status: Active')
  await admin.upload('Add a photo', png)
  await admin.wait(`document.querySelector('img.pet-photo')?.naturalWidth > 0`)
  check('pet photo is uploaded and shown', true)

  await admin.go('#/search')
  await admin.fill({ 'Owner name': 'Mil' })
  await admin.click(`button('Search')`)
  await admin.click(`link('Milo')`)
  check('search finds the pet', true)

  await admin.click(`link('Book appointment')`)
  await admin.fill({ 'Date and time': '2030-03-04T10:00', Complaint: 'Annual shot' })
  await admin.choose('Doctor', 'Vera Vet')
  await admin.click(`button('Book')`)
  await admin.text('Status: Booking')
  const visit = await admin.run('location.hash')
  await admin.click(`button('Check in')`)
  await admin.text('Status: CheckIn')
  check('appointment is booked and checked in', true)

  const vet = await newPage(send)
  await vet.go()
  await vet.signIn('vera')
  await vet.go(visit)
  await vet.click(`button('Start treatment')`)
  await vet.text('Status: InProgress')
  await vet.fill({ Diagnosis: 'Healthy' })
  await vet.click(`button('Save record')`)
  await vet.fill({ 'Weight today': '4.3' })
  await vet.click(`button('Record weight')`)
  await vet.wait(`byLabel('Weight today').value === ''`)
  await vet.choose('Item', 'Rabies shot')
  await vet.click(`button('Add item')`)
  await vet.wait(`document.querySelector('table[aria-label="Items"]').innerText.includes('Rabies shot')`)
  await vet.choose('Drug', 'Amoxicillin')
  await vet.fill({ Dosage: '1 tablet', Frequency: 'daily', 'Course (days)': '3' })
  await vet.click(`button('Prescribe')`)
  await vet.text('1 tablet, daily, 3 days')
  await vet.upload('Add a file', png)
  await vet.text('photo.png')
  check('veterinarian records the visit', true)
  check('veterinarian sees no money', await vet.run(`!/Total:|Balance:|Price|40\\.00/.test(document.body.innerText)`))
  await vet.click(`button('Ready for discharge')`)
  await vet.text('Status: Ready')

  await admin.go('#/')
  await admin.go(visit)
  await admin.text('Balance: 40.00')
  await admin.click(`button('Mark as paid')`)
  await admin.text('cannot be Paid')
  check('unpaid appointment cannot be marked paid', true)
  await admin.fill({ Amount: '40' })
  await admin.click(`button('Record payment')`)
  await admin.text('Balance: 0.00')
  await admin.fill({ 'Reason for reversal': 'Wrong method' })
  await admin.click(`button('Reverse')`)
  await admin.text('Balance: 40.00')
  check('payment is reversed and the original stays', await admin.run(`document.body.innerText.includes(': 40.00') && document.body.innerText.includes('(reversal: Wrong method)')`))
  await admin.fill({ Amount: '40' })
  await admin.click(`button('Record payment')`)
  await admin.text('Balance: 0.00')
  await admin.click(`button('Mark as paid')`)
  await admin.text('Status: Paid')
  await admin.click(`button('Roll back one step')`)
  await admin.text('Status: Ready')
  await admin.click(`button('Mark as paid')`)
  await admin.click(`button('Close')`)
  await admin.text('Status: Closed')
  await admin.fill({ 'Correction note': 'Checked at closing' })
  await admin.click(`button('Add note')`)
  await admin.wait(`document.body.innerText.includes('E2E Administrator: Checked at closing')`)
  check('closed, with a correction note and no way back', await admin.run(`!button('Roll back one step')`))
  await admin.click(`link('Invoice')`)
  await admin.text('Total: 40.00')
  check('invoice shows the visit', await admin.run(`document.body.innerText.includes('Rabies shot')`))

  await admin.go('#/search')
  await admin.fill({ 'Owner name': 'Milo' })
  await admin.click(`button('Search')`)
  await admin.click(`link('Milo')`)
  await admin.text('Diagnosis: Healthy')
  await admin.wait(`document.body.innerText.includes('Rabies shot (Vera Vet)')`)
  check('pet card shows history, vaccination and weight', await admin.run(`document.body.innerText.includes('Current weight: 4.3 kg')`))

  check('no password in server output', !serverOutput.includes(password))
  check('no server errors other than aborted requests', serverOutput.split(/^(?=(?:info|warn|fail|crit): )/m)
    .filter((e) => /^(fail|crit): /.test(e))
    .every((e) => /Operation cancelled by user|TaskCanceledException|OperationCanceledException/.test(e)))
} catch (error) {
  check(String(error.message ?? error), false)
  console.log(serverOutput.split('\n').filter((l) => /fail|Exception|warn/.test(l)).slice(-10).join('\n'))
} finally {
  for (const child of processes) spawnSync('taskkill', ['/pid', String(child.pid), '/t', '/f'])
  await sleep(1500)
  try {
    ef('drop', '--force')
    console.log('database dropped')
  } catch (error) {
    console.log('drop failed', database, error.message)
  }
  // Only the folder this run created.
  try {
    rmSync(out, { recursive: true, force: true })
  } catch {
    console.log('left behind', out)
  }
  console.log(`${results.filter(Boolean).length} of ${results.length} checks passed`)
  process.exit(results.every(Boolean) ? 0 : 1)
}
