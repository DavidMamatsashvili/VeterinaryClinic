# Hooks

`observe.mjs` handles four hooks registered in `.claude/settings.json`. It needs `node` on the path.

| Hook | What it does |
|---|---|
| `PreToolUse` | Logs the call. Refuses a `git push` by a workflow agent, and an orchestrator write outside `.claude/logs/`. |
| `PostToolUse` | Logs that the call completed. |
| `SubagentStop` | Logs the end of an agent run and rebuilds `TOOLS_USED.md`. |
| `Stop` | Logs the end of a turn and rebuilds `TOOLS_USED.md`. |

The log is `.claude/logs/tool-use.jsonl`: time, session, event, agent, tool name and call ID. Tool inputs and outputs are never recorded. A call with no `PostToolUse` entry (failed, denied or interrupted) is counted as "Not completed".

The hooks apply to every Claude Code session in this project, not only orchestrator runs. The refusals are a guard rail, not a sandbox: they match tool arguments, and a shell command can still write files.

## `TOOLS_USED.md`

Written to `.claude/context/TOOLS_USED.md`, which is not tracked by Git. Its structure:

```markdown
# Tools used

Sessions: 1. Subagent runs finished: 2.

| Agent | Tool | Calls | Not completed |
|---|---|---|---|
| code-reviewer | Read | 4 | 0 |
| test-runner | Bash | 6 | 1 |
```
