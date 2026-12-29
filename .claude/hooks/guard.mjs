// PreToolUse guard for the orchestrator only, registered in .claude/agents/orchestrator.md.
// Default deny. It never grants a permission: an allowed call still goes through the normal permission rules.
import { appendFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

const workers = ['implementation', 'code-reviewer', 'test-runner', 'planner']
const word = String.raw`(?: (?:[A-Za-z0-9_./-]+|"[A-Za-z0-9_./ ()-]+"))`
const commands = [
  new RegExp(`^node \\.claude/scripts/orchestrator\\.mjs${word}*$`),
  /^git status --porcelain -uall$/,
  /^git log --oneline -n \d+$/,
]

export function refusal({ tool_name: tool, tool_input: args = {} }, root) {
  // SubagentHandback only returns the report to the caller; refusing it loses the report.
  if (['Read', 'Grep', 'Glob', 'SubagentHandback'].includes(tool)) return null
  if (tool === 'Agent') {
    return workers.includes(args.subagent_type) ? null : `The orchestrator may only start: ${workers.join(', ')}.`
  }
  if (tool === 'Write') {
    const target = path.relative(root, path.resolve(root, String(args.file_path ?? ''))).replaceAll('\\', '/')
    return target === '.claude/logs/orchestrator/run.md'
      ? null
      : 'The orchestrator coordinates only. It may write .claude/logs/orchestrator/run.md and nothing else.'
  }
  if (tool === 'Bash') {
    return commands.some((allowed) => allowed.test(String(args.command ?? '')))
      ? null
      : 'The orchestrator may only run .claude/scripts/orchestrator.mjs, "git status --porcelain -uall" and "git log --oneline -n N".'
  }
  return `The orchestrator may not use ${tool}.`
}

function main() {
  const input = JSON.parse(readFileSync(0, 'utf8'))
  const root = process.env.CLAUDE_PROJECT_DIR ?? input.cwd
  const logs = path.join(root, '.claude', 'logs')
  mkdirSync(path.join(logs, 'orchestrator'), { recursive: true })
  const reason = refusal(input, root)
  if (reason) {
    const entry = { time: new Date().toISOString(), session: input.session_id, event: 'GuardRefused', agent: 'orchestrator', tool: input.tool_name }
    appendFileSync(path.join(logs, 'tool-use.jsonl'), `${JSON.stringify(entry)}\n`)
    process.stderr.write(reason)
    process.exitCode = 2
    return
  }
  // Pre-flight refuses to start work unless this marker is fresh, so a skipped hook cannot go unnoticed.
  writeFileSync(path.join(logs, 'orchestrator', 'guard-active'), String(Date.now()))
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  try {
    main()
  } catch (error) {
    // Exit 2 blocks the call: a broken guard must not let anything through.
    process.stderr.write(`orchestrator guard failed: ${error.message}`)
    process.exitCode = 2
  }
}
