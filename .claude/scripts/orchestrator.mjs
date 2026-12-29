// Deterministic checks for the orchestrator agent.
//   preflight [INC-ID ...]   is there runnable work, and is the repository ready for it
//   attempt <INC-ID>         count one implementation attempt; refuses past the limit
//   scan                     look for secrets and local-only files in the staged changes
// Every command prints one JSON object; act on its "result". Exit code 1 means the check refused.
import { execFileSync } from 'node:child_process'
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

export const MAX_RETRIES = 3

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

const forbiddenFile =
  /(^|\/)(\.qa|\.playwright-mcp|App_Data|node_modules|bin|obj|dist)\/|settings\.local\.json$|(^|\/)\.env(?!\.example$)(?!\.development$)|\.(pem|key|pfx|p12|mdf|ldf|bak|log)$/

const secretPatterns = {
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

const git = (...args) => execFileSync('git', args, { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 })

function preflight(requested) {
  // Pending work is checked first: with none, nothing else matters and nothing is written.
  const work = selectWork(parsePlan(readFileSync('context/PLAN.md', 'utf8')), requested)
  if (work.result !== 'READY') return work
  const problems = []
  const branch = git('branch', '--show-current').trim()
  if (!branch.startsWith('feature/')) problems.push(`Branch "${branch}" is not a feature branch.`)
  if (git('status', '--porcelain').trim()) problems.push('The working tree is not clean.')
  if (!existsSync('context/PROGRESS.md')) problems.push('context/PROGRESS.md is missing.')
  return problems.length ? { result: 'BLOCKED', reason: problems.join(' ') } : { ...work, branch }
}

function attempt(id) {
  if (!/^INC-\d+[A-Z]?$/.test(id ?? '')) return { result: 'BLOCKED', reason: 'Give one increment ID.' }
  const file = '.claude/logs/orchestrator/attempts.json'
  const state = existsSync(file) ? JSON.parse(readFileSync(file, 'utf8')) : {}
  const next = recordAttempt(state, id)
  if (!next.allowed) {
    return { result: 'CIRCUIT_OPEN', id, reason: `${id} used its first attempt and ${MAX_RETRIES} retries.` }
  }
  mkdirSync(path.dirname(file), { recursive: true })
  writeFileSync(file, JSON.stringify(next.state, null, 2))
  return { result: 'READY', id, attempt: next.attempt, retriesLeft: MAX_RETRIES + 1 - next.attempt }
}

function scan() {
  const names = git('diff', '--cached', '--name-only', '--diff-filter=ACMR', '-z').split('\0').filter(Boolean)
  if (!names.length) return { result: 'BLOCKED', reason: 'Nothing is staged.' }
  const findings = scanFiles(names.map((name) => ({ name, content: git('show', `:${name}`) })))
  return findings.length ? { result: 'BLOCKED', findings } : { result: 'READY', files: names.length }
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  const [command, ...args] = process.argv.slice(2)
  const commands = { preflight: () => preflight(args), attempt: () => attempt(args[0]), scan }
  const output = commands[command]?.() ?? { result: 'BLOCKED', reason: 'Use: preflight | attempt | scan' }
  console.log(JSON.stringify(output, null, 2))
  process.exitCode = ['READY', 'NO_PENDING_WORK'].includes(output.result) ? 0 : 1
}
