// Run: node --test .claude/scripts/orchestrator.test.mjs
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import path from 'node:path'
import { test } from 'node:test'
import { record, refusal, summarize } from '../hooks/observe.mjs'
import { MAX_RETRIES, parsePlan, recordAttempt, scanFiles, selectWork } from './orchestrator.mjs'

const increment = (id, status, dependencies) =>
  `### ${id} — Title ${id}\n\n- **Status:** ${status}\n- **Dependencies:** Increments: ${dependencies}. Blocking questions: none (see INC-99).\n`
const plan = (...blocks) => parsePlan(`# Plan\n\n${blocks.join('\n')}`)

test('the real plan is parsed, and every increment is completed', () => {
  const increments = parsePlan(readFileSync('context/PLAN.md', 'utf8'))
  assert.equal(increments.length, 21)
  assert.equal(selectWork(increments).result, 'NO_PENDING_WORK')
  assert.deepEqual(increments.find((i) => i.id === 'INC-12').dependencies, ['INC-07', 'INC-09', 'INC-11'])
})

test('pending increments are ordered by their dependencies', () => {
  const work = selectWork(
    plan(increment('INC-01', 'completed', 'none'), increment('INC-02', 'pending', 'INC-03'), increment('INC-03', 'pending', 'INC-01')),
  )
  assert.deepEqual(work.queue.map((i) => i.id), ['INC-03', 'INC-02'])
})

test('work that cannot start is blocked', () => {
  const increments = plan(increment('INC-01', 'blocked', 'none'), increment('INC-02', 'pending', 'INC-01'))
  assert.equal(selectWork(increments).result, 'BLOCKED')
  assert.equal(selectWork(increments, ['INC-02']).result, 'BLOCKED')
  assert.equal(selectWork(increments, ['INC-77']).result, 'BLOCKED')
})

test('the circuit opens after the first attempt and three retries', () => {
  let state = {}
  for (let n = 1; n <= MAX_RETRIES + 1; n++) {
    const next = recordAttempt(state, 'INC-01')
    assert.equal(next.allowed, true)
    state = next.state
  }
  assert.equal(recordAttempt(state, 'INC-01').allowed, false)
})

test('secrets and local-only files are reported', () => {
  const findings = scanFiles([
    { name: '.qa/secrets.env', content: '' },
    { name: 'a.json', content: `Server=x;Password=${'hunter2'};` },
    { name: 'frontend/.env.development', content: 'BACKEND_URL=http://localhost:5080' },
    { name: 'b.cs', content: 'var ok = true;' },
  ])
  assert.deepEqual(findings.map((f) => f.file), ['.qa/secrets.env', 'a.json'])
})

test('the orchestrator may write only its logs, and workflow agents may not push', () => {
  const root = path.resolve('.')
  const write = (file_path, agent_type = 'orchestrator') => refusal({ agent_type, tool_name: 'Write', tool_input: { file_path } }, root)
  assert.equal(write(path.join(root, '.claude', 'logs', 'orchestrator', 'run.md')), null)
  assert.ok(write(path.join(root, 'frontend', 'src', 'App.tsx')))
  assert.ok(write('.claude/logs/../../README.md'))
  assert.equal(write(path.join(root, 'frontend', 'src', 'App.tsx'), 'implementation'), null)
  assert.ok(refusal({ agent_type: 'implementation', tool_name: 'Bash', tool_input: { command: 'git -C . push origin x' } }, root))
  assert.equal(refusal({ tool_name: 'Bash', tool_input: { command: 'git push' } }, root), null)
})

test('the summary counts calls per agent and never holds tool inputs', () => {
  const call = (event, id) =>
    record({ session_id: 's', hook_event_name: event, agent_type: 'test-runner', tool_name: 'Bash', tool_use_id: id, tool_input: { command: 'secret-value' } }, 't')
  const entries = [call('PreToolUse', '1'), call('PostToolUse', '1'), call('PreToolUse', '2')]
  assert.match(summarize(entries), /\| test-runner \| Bash \| 2 \| 1 \|/)
  assert.doesNotMatch(JSON.stringify(entries), /secret-value/)
})
