// Isolated environment for browser QA: API on 5090, Vite on 5183 and a database of its own.
//   init   create .qa/secrets.env with disposable passwords (needed before Playwright MCP can start)
//   start  run until "stop" is asked for, then drop the database this run created
//   stop   ask a running environment to stop, or clean up after one that was killed
import { spawn, spawnSync } from 'node:child_process'
import { randomUUID } from 'node:crypto'
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { connect } from 'node:net'
import { tmpdir } from 'node:os'
import path from 'node:path'

const root = path.resolve(import.meta.dirname, '..', '..')
const backend = path.join(root, 'backend')
const project = path.join(backend, 'src', 'VeterinaryClinic.Api')
const qa = path.join(root, '.qa')
const secretsFile = path.join(qa, 'secrets.env')
const stateFile = path.join(qa, 'state.json')
const stopFile = path.join(qa, 'stop')
const apiPort = 5090
const webPort = 5183
const sleep = (ms) => new Promise((r) => setTimeout(r, ms))

function init() {
  mkdirSync(qa, { recursive: true })
  if (existsSync(secretsFile)) return console.log('.qa/secrets.env already exists')
  writeFileSync(secretsFile, `QA_ADMIN_PASSWORD=pw-${randomUUID()}\nQA_VET_PASSWORD=pw-${randomUUID()}\n`)
  console.log('created .qa/secrets.env; reconnect the Playwright MCP server')
}

function environment(database) {
  // Only a name this script generated is ever created or dropped.
  if (!/^VeterinaryClinic_QA_[0-9a-f]{32}$/.test(database)) throw new Error(`Not a QA database name: ${database}`)
  return {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: 'Development',
    ConnectionStrings__DefaultConnection: `Server=${process.env.E2E_SQL_SERVER ?? '.\\SQLEXPRESS'};Database=${database};Trusted_Connection=True;TrustServerCertificate=True`,
    BACKEND_URL: `http://localhost:${apiPort}`,
  }
}

function dotnet(env, ...args) {
  const run = spawnSync('dotnet', args, { cwd: backend, env, encoding: 'utf8' })
  if (run.status !== 0) throw new Error(run.stdout + run.stderr)
  return run.stdout
}

const ef = (env, ...args) => dotnet(env, 'ef', ...args, '--project', 'src/VeterinaryClinic.Api', '--configuration', 'QA')

const listening = (port, host) =>
  new Promise((resolve) => {
    const socket = connect({ port, host })
    socket.once('connect', () => {
      socket.destroy()
      resolve(true)
    })
    socket.once('error', () => resolve(false))
  })
const busy = async (port) => (await listening(port, '127.0.0.1')) || (await listening(port, '::1'))

const readState = () => (existsSync(stateFile) ? JSON.parse(readFileSync(stateFile, 'utf8')) : null)

function cleanUp({ database, files }) {
  ef(environment(database), 'database', 'drop', '--force')
  rmSync(files, { recursive: true, force: true })
  rmSync(stateFile, { force: true })
  rmSync(stopFile, { force: true })
  console.log(`dropped ${database}`)
}

async function start() {
  if (!existsSync(secretsFile)) throw new Error('Run "npm run qa:init" first.')
  if (readState()) throw new Error('A QA environment is recorded already. Run "npm run qa:stop" first.')
  for (const port of [apiPort, webPort]) {
    if (await busy(port)) throw new Error(`Port ${port} is in use.`)
  }
  const secrets = Object.fromEntries(
    readFileSync(secretsFile, 'utf8').trim().split(/\r?\n/).map((line) => line.split('=')),
  )
  const database = `VeterinaryClinic_QA_${randomUUID().replaceAll('-', '')}`
  const files = path.join(tmpdir(), database)
  const env = {
    ...environment(database),
    FirstAdministrator__UserName: 'qa.admin',
    FirstAdministrator__Password: secrets.QA_ADMIN_PASSWORD,
    FirstAdministrator__FullName: 'QA Administrator',
    Storage__Path: files,
  }
  const state = { database, files, heartbeat: Date.now() }
  const save = () => writeFileSync(stateFile, JSON.stringify({ ...state, heartbeat: Date.now() }))
  rmSync(stopFile, { force: true })
  save()

  const children = []
  let failure = null
  let stopping = false
  process.on('SIGINT', () => (stopping = true))
  const beat = setInterval(save, 1000)
  try {
    dotnet(env, 'build', 'src/VeterinaryClinic.Api', '--configuration', 'QA')
    // Isolation check: the tools must resolve to the QA database before anything is written.
    const info = ef(env, 'dbcontext', 'info', '--no-build')
    if (!info.includes(database)) throw new Error(`Isolation check failed:\n${info}`)
    console.log(`isolated: using ${database}`)
    ef(env, 'database', 'update', '--no-build')
    const run = (command, args, cwd) => {
      const child = spawn(command, args, { cwd, env, stdio: 'ignore' })
      child.on('exit', (code) => {
        if (!stopping) failure = `${command} ended with code ${code}`
      })
      children.push(child)
    }
    run('dotnet', ['bin/QA/net10.0/VeterinaryClinic.Api.dll', '--urls', `http://localhost:${apiPort}`], project)
    run(process.execPath, ['node_modules/vite/bin/vite.js', '--port', String(webPort), '--strictPort'], path.join(root, 'frontend'))

    let ready = false
    for (let i = 0; i < 400 && !ready && !failure; i++) {
      ready = await fetch(`http://localhost:${webPort}/api/health`).then((r) => r.ok, () => false)
      if (!ready) await sleep(100)
    }
    if (!ready) throw new Error(failure ?? 'The servers did not become healthy.')
    console.log(`QA environment ready: http://localhost:${webPort} (user qa.admin)`)
    while (!stopping && !failure && !existsSync(stopFile)) await sleep(500)
    if (failure) throw new Error(failure)
  } finally {
    stopping = true
    clearInterval(beat)
    for (const child of children) spawnSync('taskkill', ['/pid', String(child.pid), '/t', '/f'])
    await sleep(1500)
    cleanUp(state)
  }
}

async function stop() {
  const state = readState()
  if (!state) return console.log('no QA environment recorded')
  if (Date.now() - state.heartbeat < 5000) {
    writeFileSync(stopFile, '')
    for (let i = 0; i < 120 && existsSync(stateFile); i++) await sleep(500)
    if (existsSync(stateFile)) throw new Error('The environment did not stop in time.')
    return console.log('stopped')
  }
  for (const port of [apiPort, webPort]) {
    if (await busy(port)) throw new Error(`Port ${port} is still in use. Stop that process, then run this again.`)
  }
  cleanUp(state)
}

const commands = { init, start, stop }
const command = commands[process.argv[2]]
if (!command) throw new Error('Use: qa-env.mjs init | start | stop')
await command()
