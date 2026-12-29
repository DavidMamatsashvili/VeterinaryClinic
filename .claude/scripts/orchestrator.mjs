// Deterministic checks for the orchestrator agent.
//   preflight [INC-ID ...]                   is there runnable work, and is the repository ready for it
//   recover <INC-ID>                         report what an unfinished increment left behind; changes nothing
//   patch <INC-ID>                           save the uncommitted diff for the reviewer
//   commit <INC-ID> <file> ...               stage exactly these files, scan them and commit
//   attempt <INC-ID>                         count one implementation attempt; refuses past the limit
//   snapshot                                 fingerprint of all uncommitted content
//   gates <DONE> <PASS> <PASS> <before>      evaluate the four verification gates
//   mode2 <INC-ID>                           is planner Mode 2 due for this increment
//   checkpoint <INC-ID> [--validated]        record a committed increment, with or without Mode 2
//   scan                                     look for secrets and local-only files in the staged changes
// Every command prints one JSON object; act on its "result". Exit code 1 means the check refused.
import { execFileSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { existsSync, mkdirSync, readFileSync, renameSync, writeFileSync } from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

export const MAX_RETRIES = 3
export const MODE2_EVERY = 3

export function parsePlan(text) {
  return text
    .split(/^### (?=INC-)/m)
    .slice(1)
    .map((block) => {
      const field = (name) => block.match(new RegExp(`^- \\*\\*${name}:\\*\\*(.*)$`, 'm'))?.[1].trim() ?? ''
      const dependencies = field('Dependencies')
      const increments = dependencies.match(/Increments:(.*?)(?:Blocking|$)/)?.[1] ?? dependencies
      return {
        id: block.match(/^INC-\d+[A-Z]?/)[0],
        title: block.split('\n')[0].replace(/^[^—]*—\s*/, '').trim(),
        status: field('Status').split(/[\s(]/)[0],
        dependencies: increments.match(/INC-\d+[A-Z]?/g) ?? [],
      }
    })
}

// Returns the requested (or all unfinished) increments in dependency order.
export function selectWork(increments, requested = []) {
  const byId = new Map(increments.map((i) => [i.id, i]))
  const unknown = requested.filter((id) => !byId.has(id))
  if (unknown.length) return { result: 'BLOCKED', reason: `Unknown increment: ${unknown.join(', ')}` }

  const open = increments.filter((i) => i.status !== 'completed')
  if (!open.length) return { result: 'NO_PENDING_WORK', reason: `All ${increments.length} increments are completed.` }

  const wanted = requested.length ? requested.map((id) => byId.get(id)) : open
  const notPending = wanted.filter((i) => i.status !== 'pending')
  if (notPending.length) {
    return { result: 'BLOCKED', reason: notPending.map((i) => `${i.id} is ${i.status || 'without a status'}`).join(', ') }
  }

  const done = new Set(increments.filter((i) => i.status === 'completed').map((i) => i.id))
  const queue = []
  let rest = [...wanted]
  while (rest.length) {
    const ready = rest.find((i) => i.dependencies.every((d) => done.has(d)))
    if (!ready) break
    queue.push({ id: ready.id, title: ready.title })
    done.add(ready.id)
    rest = rest.filter((i) => i !== ready)
  }
  const waiting = rest.map((i) => `${i.id} waits for ${i.dependencies.filter((d) => !done.has(d)).join(', ')}`)
  if (!queue.length) return { result: 'BLOCKED', reason: waiting.join('; ') }
  return { result: 'READY', queue, waiting }
}

export function recordAttempt(state, id) {
  const used = state[id] ?? 0
  if (used > MAX_RETRIES) return { state, allowed: false, attempt: used }
  return { state: { ...state, [id]: used + 1 }, allowed: true, attempt: used + 1 }
}

export function evaluateGates({ implementation, review, tests, before, after }) {
  if (before !== after) return { result: 'STOP', failed: ['G4 verification changed files'] }
  if (tests === 'BLOCKED') return { result: 'STOP', failed: ['G3 the environment blocked the tests'] }
  const failed = [
    implementation !== 'DONE' && 'G1 implementation',
    review !== 'PASS' && 'G2 review',
    tests !== 'PASS' && 'G3 tests',
  ].filter(Boolean)
  return failed.length ? { result: 'RETRY', failed } : { result: 'PASSED', failed }
}

// Looks only at the increment's own progress section.
export function deviationNoted(progress, id) {
  const section = progress.split(/^(?=##)/m).find((part) => new RegExp(`^###+ ${id}(?![0-9A-Z])`).test(part)) ?? ''
  return section.split('\n').some((text) => /deviat/i.test(text) && !/deviations?\**\s*:\**\s*none\b|no deviations?/i.test(text))
}

export function mode2Due(sinceLast, id, progress) {
  if (deviationNoted(progress, id)) return { due: true, reason: `The progress notes for ${id} mention a deviation.` }
  const covered = [...sinceLast.filter((done) => done !== id), id]
  if (covered.length >= MODE2_EVERY) return { due: true, reason: `${covered.length} increments since the last validation.`, covered }
  return { due: false, reason: `${covered.length} of ${MODE2_EVERY} increments since the last validation.` }
}

export const checkpoint = (sinceLast, id, validated) => (validated ? [] : [...sinceLast.filter((done) => done !== id), id])

const forbiddenFile =
  /(^|\/)(\.qa|\.playwright-mcp|App_Data|node_modules|bin|obj|dist)\/|settings\.local\.json$|(^|\/)\.env(?!\.example$)(?!\.development$)|\.(pem|key|pfx|p12|mdf|ldf|bak|log)$/

export const secretPatterns = {
  'private key': /-----BEGIN [A-Z ]*PRIVATE KEY/,
  'access token': /(ghp|gho|github_pat)_[A-Za-z0-9_]{20,}|sk-[A-Za-z0-9_-]{20,}|AKIA[0-9A-Z]{16}/,
  'signed token': /eyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{10,}|CfDJ8[A-Za-z0-9_-]{20,}/,
  'connection password': /(User ID|Uid|Password|Pwd)=[^;"'$\s{}<>]+;/,
  'generated QA password': /pw-[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/,
}

export function scanFiles(files) {
  const findings = []
  for (const { name, content } of files) {
    if (forbiddenFile.test(name)) findings.push({ file: name, kind: 'local-only file' })
    for (const [kind, pattern] of Object.entries(secretPatterns)) {
      if (pattern.test(content)) findings.push({ file: name, kind })
    }
  }
  return findings
}

// Increments that were attempted, are no longer pending and have no commit: a run stopped part way.
export function unfinished(attempts, increments, subjects) {
  return increments
    .filter((i) => attempts[i.id] && i.status !== 'pending' && !subjects.some((s) => s.startsWith(`${i.id}: `)))
    .map((i) => i.id)
}

export function diagnose({ status, changes, committed, attempts }) {
  if (committed && !changes) return 'Committed. Nothing to recover.'
  if (committed) return 'Committed, but the tree has further changes. Review them before the next run.'
  if (status === 'completed') return 'Marked completed but never committed. Verify with review and tests, then commit or set the status back.'
  if (status === 'blocked') return 'Blocked. Decide on the Mode 3 proposal before changing the status.'
  if (status === 'in_progress' && changes) return 'Partial work is in the tree. Review it, then finish it or set it aside.'
  if (status === 'in_progress') return 'No uncommitted work. The status may be set back to pending; the attempts stay counted.'
  return attempts ? 'Pending again. Earlier attempts stay counted.' : 'Pending and never attempted.'
}

const git = (...args) => execFileSync('git', args, { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 })
const plannedIncrements = () => parsePlan(readFileSync('context/PLAN.md', 'utf8'))
const subjects = () => git('log', '--format=%s').split('\n')
const changedFiles = () =>
  git('status', '--porcelain', '--no-renames', '-uall', '-z')
    .split('\0')
    .filter(Boolean)
    .map((entry) => entry.slice(3))
const stateDirectory = '.claude/logs/orchestrator'
const readState = (name, empty) => {
  const file = path.join(stateDirectory, name)
  if (!existsSync(file)) return empty
  try {
    return JSON.parse(readFileSync(file, 'utf8'))
  } catch {
    // Never treat an unreadable counter as zero.
    throw new Error(`${file.replaceAll('\\', '/')} is unreadable. Repair it by hand; do not delete it.`)
  }
}
const writeState = (name, value) => {
  mkdirSync(stateDirectory, { recursive: true })
  // Write then rename, so an interruption leaves the old value or the new one, never half of one.
  const file = path.join(stateDirectory, name)
  writeFileSync(`${file}.tmp`, JSON.stringify(value, null, 2))
  renameSync(`${file}.tmp`, file)
}
const validId = (id) => /^INC-\d+[A-Z]?$/.test(id ?? '')
const badId = { result: 'BLOCKED', reason: 'Give one increment ID.' }

function preflight(requested) {
  // Read-only: with nothing to run, nothing is written.
  const increments = plannedIncrements()
  const stopped = unfinished(readState('attempts.json', {}), increments, subjects())
  if (stopped.length) {
    return { result: 'BLOCKED', reason: `Unfinished: ${stopped.join(', ')}. Run "recover <ID>" and see the recovery procedure.` }
  }
  const work = selectWork(increments, requested)
  if (work.result !== 'READY') return work
  const problems = []
  const marker = path.join(stateDirectory, 'guard-active')
  if (!existsSync(marker) || Date.now() - Number(readFileSync(marker, 'utf8')) > 60_000) {
    problems.push('The coordinator guard is not running. Accept the workspace trust dialog, and run this only as the orchestrator.')
  }
  const branch = git('branch', '--show-current').trim()
  if (!branch.startsWith('feature/')) problems.push(`Branch "${branch}" is not a feature branch.`)
  if (git('status', '--porcelain').trim()) problems.push('The working tree is not clean.')
  if (!existsSync('context/PROGRESS.md')) problems.push('context/PROGRESS.md is missing.')
  return problems.length ? { result: 'BLOCKED', reason: problems.join(' ') } : { ...work, branch }
}

function attempt(id) {
  if (!validId(id)) return badId
  const increment = plannedIncrements().find((i) => i.id === id)
  if (!increment) return { result: 'BLOCKED', reason: `${id} is not in context/PLAN.md.` }
  const counted = readState('attempts.json', {})
  if (!counted[id] && increment.status !== 'pending') {
    return { result: 'BLOCKED', reason: `${id} is ${increment.status} but has no attempt history. It was not reset; check it by hand.` }
  }
  const next = recordAttempt(counted, id)
  if (!next.allowed) {
    return { result: 'CIRCUIT_OPEN', id, reason: `${id} used its first attempt and ${MAX_RETRIES} retries.` }
  }
  writeState('attempts.json', next.state)
  return { result: 'READY', id, attempt: next.attempt, retriesLeft: MAX_RETRIES + 1 - next.attempt }
}

function recover(id) {
  if (!validId(id)) return badId
  const increment = plannedIncrements().find((i) => i.id === id)
  if (!increment) return { result: 'BLOCKED', reason: `${id} is not in context/PLAN.md.` }
  const changes = changedFiles()
  const state = {
    status: increment.status,
    branch: git('branch', '--show-current').trim(),
    attempts: readState('attempts.json', {})[id] ?? 0,
    committed: subjects().some((s) => s.startsWith(`${id}: `)),
  }
  return { result: 'READY', id, ...state, changedFiles: changes, advice: diagnose({ ...state, changes: changes.length }) }
}

function patch(id) {
  if (!validId(id)) return badId
  mkdirSync(stateDirectory, { recursive: true })
  const file = `${stateDirectory}/${id}.patch`
  writeFileSync(file, git('diff', 'HEAD'))
  return { result: 'READY', patch: file, changedFiles: changedFiles() }
}

function commit(id, files) {
  const increment = validId(id) && plannedIncrements().find((i) => i.id === id)
  if (!increment) return badId
  const refuse = (reason) => ({ result: 'BLOCKED', reason })
  if (!git('branch', '--show-current').trim().startsWith('feature/')) return refuse('Commits go on a feature branch.')
  if (git('diff', '--cached', '--name-only').trim()) return refuse('Something is already staged.')
  const changed = new Set(changedFiles())
  const unknown = files.filter((file) => !changed.has(file))
  if (!files.length || unknown.length) return refuse(`Name changed files exactly. Not changed: ${unknown.join(', ') || 'none given'}`)
  git('add', '--', ...files)
  const checked = scan()
  if (checked.result !== 'READY') {
    git('restore', '--staged', '--', ...files)
    return checked
  }
  git('commit', '-q', '-m', `${id}: ${increment.title}`, '-m', 'Co-Authored-By: Claude Code <noreply@anthropic.com>')
  return { result: 'READY', commit: git('rev-parse', '--short', 'HEAD').trim(), files: files.length, leftUncommitted: changedFiles() }
}

function snapshot() {
  const hash = createHash('sha256').update(git('status', '--porcelain', '-uall')).update(git('diff', 'HEAD', '--binary'))
  for (const file of git('ls-files', '--others', '--exclude-standard', '-z').split('\0').filter(Boolean)) {
    hash.update(file).update(readFileSync(file))
  }
  return { result: 'READY', snapshot: hash.digest('hex') }
}

function gates([implementation, review, tests, before]) {
  return evaluateGates({ implementation, review, tests, before, after: snapshot().snapshot })
}

function mode2(id) {
  if (!validId(id)) return badId
  const progress = readFileSync('context/PROGRESS.md', 'utf8')
  return { result: 'READY', ...mode2Due(readState('mode2.json', []), id, progress) }
}

function commitRecorded(id, flag) {
  if (!validId(id)) return badId
  const since = checkpoint(readState('mode2.json', []), id, flag === '--validated')
  writeState('mode2.json', since)
  return { result: 'READY', sinceLastValidation: since }
}

function scan() {
  const names = git('diff', '--cached', '--name-only', '--diff-filter=ACMR', '-z').split('\0').filter(Boolean)
  if (!names.length) return { result: 'BLOCKED', reason: 'Nothing is staged.' }
  const findings = scanFiles(names.map((name) => ({ name, content: git('show', `:${name}`) })))
  return findings.length ? { result: 'BLOCKED', findings } : { result: 'READY', files: names.length }
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  const [command, ...args] = process.argv.slice(2)
  // State lives at the repository root, whatever folder the command is run from.
  process.chdir(git('rev-parse', '--show-toplevel').trim())
  const commands = {
    preflight: () => preflight(args),
    recover: () => recover(args[0]),
    patch: () => patch(args[0]),
    commit: () => commit(args[0], args.slice(1)),
    attempt: () => attempt(args[0]),
    snapshot,
    gates: () => gates(args),
    mode2: () => mode2(args[0]),
    checkpoint: () => commitRecorded(args[0], args[1]),
    scan,
  }
  let output
  try {
    output = commands[command]?.() ?? {
      result: 'BLOCKED',
      reason: 'Use: preflight | recover | attempt | patch | snapshot | gates | mode2 | commit | checkpoint | scan',
    }
  } catch (error) {
    output = { result: 'BLOCKED', reason: error.message }
  }
  console.log(JSON.stringify(output, null, 2))
  process.exitCode = ['READY', 'NO_PENDING_WORK', 'PASSED', 'RETRY'].includes(output.result) ? 0 : 1
}
