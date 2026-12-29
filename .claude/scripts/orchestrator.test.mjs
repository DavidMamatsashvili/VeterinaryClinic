// Run: node --test .claude/scripts/orchestrator.test.mjs
// Git and state tests work in a throwaway repository under the system temp directory.
import assert from 'node:assert/strict'
import { execFileSync, spawnSync } from 'node:child_process'
import { appendFileSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { test } from 'node:test'
import { fileURLToPath } from 'node:url'
import {
  MAX_RETRIES,
  checkpoint,
  diagnose,
  evaluateGates,
  mode2Due,
  parsePlan,
  recordAttempt,
  scanFiles,
  selectWork,
  unfinished,
} from './orchestrator.mjs'
import { refusal } from '../hooks/guard.mjs'
import { record, report } from '../hooks/observe.mjs'

const here = path.dirname(fileURLToPath(import.meta.url))
const claude = path.join(here, '..')
const script = path.join(here, 'orchestrator.mjs')
const hook = path.join(claude, 'hooks', 'observe.mjs')
const guard = path.join(claude, 'hooks', 'guard.mjs')

const increment = (id, status, dependencies) =>
  `### ${id} — Title ${id}\n\n- **Status:** ${status}\n- **Dependencies:** Increments: ${dependencies}. Blocking questions: none (see INC-99).\n`
const planText = (...blocks) => `# Plan\n\n${blocks.join('\n')}`
const plan = (...blocks) => parsePlan(planText(...blocks))

function repository(planned) {
  const root = mkdtempSync(path.join(tmpdir(), 'orchestrator-test-'))
  const git = (...args) => execFileSync('git', ['-c', 'user.name=t', '-c', 'user.email=t@example.org', ...args], { cwd: root, encoding: 'utf8', stdio: 'pipe' })
  const write = (file, text) => {
    mkdirSync(path.dirname(path.join(root, file)), { recursive: true })
    writeFileSync(path.join(root, file), text)
  }
  const run = (...args) => {
    const done = spawnSync(process.execPath, [script, ...args], { cwd: root, encoding: 'utf8' })
    return { code: done.status, ...JSON.parse(done.stdout) }
  }
  git('init', '-q', '-b', 'master')
  write('.gitignore', '.claude/logs/\n')
  write('context/PLAN.md', planned)
  write('context/PROGRESS.md', '# Progress\n')
  git('add', '.gitignore', 'context')
  git('commit', '-q', '-m', 'baseline')
  return { root, git, write, run, remove: () => rmSync(root, { recursive: true, force: true }) }
}

test('the real plan is parsed, and every increment is completed', () => {
  const increments = parsePlan(readFileSync(path.join(claude, '..', 'context', 'PLAN.md'), 'utf8'))
  assert.equal(increments.length, 22)
  assert.equal(selectWork(increments).result, 'NO_PENDING_WORK')
  assert.deepEqual(increments.find((i) => i.id === 'INC-12').dependencies, ['INC-07', 'INC-09', 'INC-11'])
})

test('pending increments are ordered by their dependencies, and blocked work does not start', () => {
  const ordered = selectWork(
    plan(increment('INC-01', 'completed', 'none'), increment('INC-02', 'pending', 'INC-03'), increment('INC-03', 'pending', 'INC-01')),
  )
  assert.deepEqual(ordered.queue.map((i) => i.id), ['INC-03', 'INC-02'])
  const blocked = plan(increment('INC-01', 'blocked', 'none'), increment('INC-02', 'pending', 'INC-01'))
  assert.equal(selectWork(blocked).result, 'BLOCKED')
  assert.equal(selectWork(blocked, ['INC-77']).result, 'BLOCKED')
})

test('pre-flight refuses the baseline branch and a dirty tree', () => {
  const repo = repository(planText(increment('INC-01', 'pending', 'none')))
  try {
    assert.match(repo.run('preflight').reason, /not a feature branch/)
    repo.git('switch', '-q', '-c', 'feature/x')
    assert.match(repo.run('preflight').reason, /guard is not running/)
    repo.write('.claude/logs/orchestrator/guard-active', String(Date.now()))
    assert.equal(repo.run('preflight').result, 'READY')
    repo.write('stray.txt', 'x')
    assert.match(repo.run('preflight').reason, /not clean/)
  } finally {
    repo.remove()
  }
})

test('one attempt and three retries are allowed, and the count survives separate runs', () => {
  assert.equal(MAX_RETRIES, 3)
  assert.equal(recordAttempt({ 'INC-01': 4 }, 'INC-01').allowed, false)
  const repo = repository(planText(increment('INC-01', 'pending', 'none')))
  try {
    for (const [attempt, retriesLeft] of [[1, 3], [2, 2], [3, 1], [4, 0]]) {
      const counted = repo.run('attempt', 'INC-01')
      assert.deepEqual([counted.attempt, counted.retriesLeft], [attempt, retriesLeft])
    }
    const refused = repo.run('attempt', 'INC-01')
    assert.deepEqual([refused.result, refused.code], ['CIRCUIT_OPEN', 1])
    assert.equal(repo.run('attempt', 'INC-01').result, 'CIRCUIT_OPEN')
  } finally {
    repo.remove()
  }
})

test('the gates pass only when all four hold', () => {
  const good = { implementation: 'DONE', review: 'PASS', tests: 'PASS', before: 'a', after: 'a' }
  assert.equal(evaluateGates(good).result, 'PASSED')
  for (const bad of [{ implementation: 'BLOCKED' }, { review: 'FAIL' }, { review: undefined }, { tests: 'FAIL' }]) {
    assert.equal(evaluateGates({ ...good, ...bad }).result, 'RETRY')
  }
  assert.equal(evaluateGates({ ...good, tests: 'BLOCKED' }).result, 'STOP')
  assert.equal(evaluateGates({ ...good, after: 'b' }).result, 'STOP')
})

test('the snapshot notices a further edit to a file that was already changed', () => {
  const repo = repository(planText(increment('INC-01', 'pending', 'none')))
  try {
    repo.write('context/PROGRESS.md', '# Progress\n\nchanged\n')
    repo.write('new.txt', 'one')
    const before = repo.run('snapshot').snapshot
    assert.equal(repo.run('gates', 'DONE', 'PASS', 'PASS', before).result, 'PASSED')
    appendFileSync(path.join(repo.root, 'context/PROGRESS.md'), 'again\n')
    assert.equal(repo.run('gates', 'DONE', 'PASS', 'PASS', before).result, 'STOP')
  } finally {
    repo.remove()
  }
})

test('Mode 2 is due on a noted deviation or on the third increment, not otherwise', () => {
  const notes = (text) => `# Progress\n\n### INC-21 — A\n\n${text}\n\n### INC-22 — B\n\n- Deviation: other increment\n`
  assert.equal(mode2Due([], 'INC-21', notes('- Deviations: none')).due, false)
  assert.equal(mode2Due(['INC-19'], 'INC-21', notes('Work done.')).due, false)
  assert.equal(mode2Due([], 'INC-21', notes('- Deviation: the endpoint was renamed')).due, true)
  assert.equal(mode2Due(['INC-19', 'INC-20'], 'INC-21', notes('- Deviations: none')).due, true)
  assert.equal(mode2Due(['INC-21', 'INC-20'], 'INC-21', '').due, false)
  assert.deepEqual(checkpoint(['INC-19'], 'INC-20', false), ['INC-19', 'INC-20'])
  assert.deepEqual(checkpoint(['INC-19', 'INC-20'], 'INC-21', true), [])
})

test('the validation count survives separate runs', () => {
  const repo = repository(planText(increment('INC-01', 'pending', 'none')))
  try {
    repo.run('checkpoint', 'INC-01')
    repo.run('checkpoint', 'INC-02')
    assert.equal(repo.run('mode2', 'INC-03').due, true)
    repo.run('checkpoint', 'INC-03', '--validated')
    assert.equal(repo.run('mode2', 'INC-04').due, false)
  } finally {
    repo.remove()
  }
})

test('the scan refuses staged secrets and local-only files', () => {
  assert.deepEqual(scanFiles([{ name: 'frontend/.env.development', content: 'BACKEND_URL=x' }]), [])
  const repo = repository(planText(increment('INC-01', 'pending', 'none')))
  try {
    assert.equal(repo.run('scan').result, 'BLOCKED')
    repo.write('ok.cs', 'var ok = true;')
    repo.git('add', 'ok.cs')
    assert.equal(repo.run('scan').result, 'READY')
    repo.write('a.json', `Server=x;Password=${'hunter2'};`)
    repo.write('db.bak', '')
    repo.git('add', 'a.json', 'db.bak')
    const refused = repo.run('scan')
    assert.deepEqual(refused.findings.map((f) => f.file), ['a.json', 'db.bak'])
    assert.doesNotMatch(JSON.stringify(refused), /hunter2/)
  } finally {
    repo.remove()
  }
})

test('the hooks open a task block per prompt and record what followed, without tool inputs', () => {
  const root = mkdtempSync(path.join(tmpdir(), 'hook-test-'))
  const send = (input) =>
    spawnSync(process.execPath, [hook], { input: JSON.stringify({ session_id: 'session-1', cwd: root, ...input }), encoding: 'utf8', env: { ...process.env, CLAUDE_PROJECT_DIR: root } })
  const report = () => readFileSync(path.join(root, '.claude', 'context', 'TOOLS_USED.md'), 'utf8')
  try {
    const first = send({ hook_event_name: 'UserPromptSubmit', prompt: `First task\nsecond line, password: ${'hunter2'}` })
    assert.deepEqual([first.status, first.stdout], [0, ''])
    assert.match(report(), /## Task 1 —[\s\S]*> First task[\s\S]*\[redacted\][\s\S]*no activity recorded yet/)
    send({ hook_event_name: 'PostToolUse', agent_type: 'test-runner', tool_name: 'Bash', tool_input: { command: 'tool-input-value' } })
    send({ hook_event_name: 'SubagentStop', agent_type: 'test-runner' })
    send({ hook_event_name: 'Stop' })
    assert.match(report(), /test-runner: Bash\n- .* test-runner: finished \(SubagentStop\)\n- .* turn ended \(Stop\)/)
    send({ hook_event_name: 'UserPromptSubmit', prompt: 'Second task' })
    assert.match(report(), /## Task 2 —[\s\S]*> Second task/)
    const log = readFileSync(path.join(root, '.claude', 'logs', 'tool-use.jsonl'), 'utf8')
    assert.doesNotMatch(log + report(), /hunter2|tool-input-value/)
    assert.equal(spawnSync(process.execPath, [hook], { input: 'not json', env: { ...process.env, CLAUDE_PROJECT_DIR: root } }).status, 1)
  } finally {
    rmSync(root, { recursive: true, force: true })
  }
})

test('background notifications do not open a task block, and their activity stays with the prompt', () => {
  const at = (event, extra) => ({ time: '2026-01-01T10:00:00.000Z', session: 's', event, agent: 'main', ...extra })
  const prompt = (text) => at('UserPromptSubmit', { prompt: text })
  const text = report([
    prompt('\n\n<pasted_content id="x">\nReal request, mentioning <task-notification></pasted_content>'),
    prompt('<task-notification>\n<task-id>a1</task-id>'),
    prompt('<agent-message from="a1">\n[Subagent hand-back]'),
    prompt('[SYSTEM NOTIFICATION - NOT USER INPUT]'),
    at('PostToolUse', { agent: 'test-runner', tool: 'Bash' }),
    prompt('/run-orchestrator --check'),
  ])
  assert.deepEqual(text.match(/^## Task \d+/gm), ['## Task 1', '## Task 2'])
  assert.match(text, /Real request[\s\S]*test-runner: Bash[\s\S]*## Task 2/)
  assert.doesNotMatch(text, /task-id|hand-back|SYSTEM NOTIFICATION/)
})

test('a missing or empty agent name is given a fallback', () => {
  const agent = (input) => record(input, 't').agent
  for (const agent_type of [undefined, '']) {
    assert.equal(agent({ hook_event_name: 'SubagentStop', agent_type }), 'unnamed subagent')
    assert.equal(agent({ hook_event_name: 'PostToolUse', agent_type }), 'main')
  }
  assert.equal(agent({ hook_event_name: 'SubagentStop', agent_type: 'planner' }), 'planner')
  const old = report([
    { time: '2026-01-01T10:00:00.000Z', session: 's', event: 'UserPromptSubmit', prompt: 'p' },
    { time: '2026-01-01T10:00:01.000Z', session: 's', event: 'SubagentStop', agent: '' },
  ])
  assert.match(old, /unnamed subagent: finished \(SubagentStop\)/)
})

test('static: registered events, agent tools and command settings', () => {
  const read = (...parts) => readFileSync(path.join(claude, ...parts), 'utf8')
  const { hooks } = JSON.parse(read('settings.json'))
  assert.deepEqual(Object.keys(hooks).sort(), [
    'PermissionDenied',
    'PostToolUse',
    'PostToolUseFailure',
    'Stop',
    'SubagentStop',
    'UserPromptSubmit',
  ])
  assert.match(read('agents', 'orchestrator.md'), /^hooks:\r?\n  PreToolUse:[\s\S]*?guard\.mjs/m)
  const tools = (agent) => read('agents', `${agent}.md`).match(/^tools: (.*)$/m)[1].split(', ')
  assert.ok(!tools('orchestrator').includes('Edit'))
  assert.deepEqual(tools('code-reviewer'), ['Read', 'Grep', 'Glob'])
  assert.ok(!tools('test-runner').some((t) => ['Write', 'Edit', 'Agent'].includes(t)))
  assert.match(read('commands', 'run-orchestrator.md'), /^disable-model-invocation: true$/m)
  const orchestrator = read('agents', 'orchestrator.md')
  for (const command of ['preflight', 'recover', 'attempt', 'patch', 'snapshot', 'gates', 'mode2', 'commit', 'checkpoint']) {
    assert.match(orchestrator, new RegExp(`orchestrator\\.mjs ${command}\\b`), command)
  }
  assert.match(orchestrator, /in a single message with two Agent calls/)
})

test('the guard lets the orchestrator coordinate and nothing else', () => {
  const root = path.resolve('.')
  const call = (tool_name, tool_input) => refusal({ tool_name, tool_input }, root)
  const script = 'node .claude/scripts/orchestrator.mjs'
  for (const allowed of [
    call('Read', { file_path: 'frontend/src/App.tsx' }),
    call('Write', { file_path: path.join(root, '.claude', 'logs', 'orchestrator', 'run.md') }),
    call('Bash', { command: `${script} commit INC-21 frontend/src/App.tsx "docs/A b.pdf"` }),
    call('Bash', { command: 'git status --porcelain -uall' }),
    call('Agent', { subagent_type: 'test-runner' }),
    call('SubagentHandback', { message: 'RUN RESULT: CHECK' }),
  ]) assert.equal(allowed, null)
  for (const file of ['frontend/src/App.tsx', 'README.md', '.claude/logs/orchestrator/attempts.json', '.claude/logs/orchestrator/../../x', '.claude/hooks/guard.mjs']) {
    assert.ok(call('Write', { file_path: file }), file)
  }
  for (const command of [
    'echo x > frontend/src/App.tsx',
    `${script} preflight; rm -rf frontend`,
    `${script} preflight && git push`,
    `${script} preflight > README.md`,
    `${script} attempt "$(id)"`,
    `${script} preflight\ngit push`,
    'git diff --output=frontend/src/App.tsx',
    'git push',
    'git add frontend/src/App.tsx',
    'git restore .',
    'node -e 1',
    'node other.mjs',
  ]) assert.ok(call('Bash', { command }), command)
  for (const tool of ['Edit', 'NotebookEdit', 'PowerShell', 'SomethingNew']) assert.ok(call(tool, {}), tool)
  assert.ok(call('Agent', { subagent_type: 'general-purpose' }))
})

test('the guard hook blocks with exit code 2, also when it cannot read its input', () => {
  const root = mkdtempSync(path.join(tmpdir(), 'guard-test-'))
  const send = (input) => spawnSync(process.execPath, [guard], { input, encoding: 'utf8', env: { ...process.env, CLAUDE_PROJECT_DIR: root } })
  try {
    const refused = send(JSON.stringify({ tool_name: 'Edit', tool_input: {} }))
    assert.deepEqual([refused.status, refused.stdout], [2, ''])
    assert.equal(send('not json').status, 2)
    const allowed = send(JSON.stringify({ tool_name: 'Read', tool_input: {} }))
    assert.deepEqual([allowed.status, allowed.stdout], [0, ''])
  } finally {
    rmSync(root, { recursive: true, force: true })
  }
})

test('counters survive subfolders, are never read as zero and are not restarted when lost', () => {
  const repo = repository(planText(increment('INC-01', 'pending', 'none')))
  try {
    repo.run('attempt', 'INC-01')
    mkdirSync(path.join(repo.root, 'sub'))
    const fromSub = spawnSync(process.execPath, [script, 'attempt', 'INC-01'], { cwd: path.join(repo.root, 'sub'), encoding: 'utf8' })
    assert.equal(JSON.parse(fromSub.stdout).attempt, 2)
    repo.write('.claude/logs/orchestrator/attempts.json', '{"INC-01":')
    assert.match(repo.run('attempt', 'INC-01').reason, /unreadable/)
    rmSync(path.join(repo.root, '.claude/logs/orchestrator/attempts.json'))
    repo.write('context/PLAN.md', planText(increment('INC-01', 'in_progress', 'none')))
    assert.match(repo.run('attempt', 'INC-01').reason, /no attempt history/)
  } finally {
    repo.remove()
  }
})

test('an interrupted increment is reported with its real state and left untouched', () => {
  const inProgress = planText(increment('INC-01', 'in_progress', 'none'))
  assert.deepEqual(unfinished({ 'INC-01': 1 }, parsePlan(inProgress), []), ['INC-01'])
  assert.deepEqual(unfinished({ 'INC-01': 1 }, parsePlan(inProgress), ['INC-01: Title']), [])
  assert.match(diagnose({ status: 'completed', changes: 2, committed: false, attempts: 1 }), /never committed/)
  const repo = repository(planText(increment('INC-01', 'pending', 'none')))
  try {
    repo.git('switch', '-q', '-c', 'feature/x')
    repo.run('attempt', 'INC-01')
    // Stopped after close-out, before the commit: without the check this would look like "no pending work".
    repo.write('context/PLAN.md', planText(increment('INC-01', 'completed', 'none')))
    repo.write('partial.ts', 'x')
    const before = repo.run('snapshot').snapshot
    assert.match(repo.run('preflight').reason, /Unfinished: INC-01/)
    const found = repo.run('recover', 'INC-01')
    assert.deepEqual([found.status, found.attempts, found.committed], ['completed', 1, false])
    assert.deepEqual(found.changedFiles.sort(), ['context/PLAN.md', 'partial.ts'])
    assert.equal(repo.run('snapshot').snapshot, before)
    assert.equal(repo.run('attempt', 'INC-01').attempt, 2)
  } finally {
    repo.remove()
  }
})

test('commit takes only the named changed files and refuses secrets', () => {
  const repo = repository(planText(increment('INC-01', 'completed', 'none')))
  try {
    repo.git('config', 'user.name', 't')
    repo.git('config', 'user.email', 't@example.org')
    repo.write('a.ts', 'ok')
    repo.write('b.ts', 'ok')
    assert.match(repo.run('commit', 'INC-01', 'a.ts').reason, /feature branch/)
    repo.git('switch', '-q', '-c', 'feature/x')
    assert.equal(repo.run('commit', 'INC-01', '.').result, 'BLOCKED')
    assert.equal(repo.run('commit', 'INC-01').result, 'BLOCKED')
    repo.write('c.json', `Server=x;Password=${'hunter2'};`)
    assert.equal(repo.run('commit', 'INC-01', 'c.json').result, 'BLOCKED')
    assert.equal(repo.git('diff', '--cached', '--name-only'), '')
    const done = repo.run('commit', 'INC-01', 'a.ts')
    assert.deepEqual([done.result, done.files, done.leftUncommitted.sort()], ['READY', 1, ['b.ts', 'c.json']])
    assert.equal(repo.git('log', '-1', '--format=%s').trim(), 'INC-01: Title INC-01')
  } finally {
    repo.remove()
  }
})
