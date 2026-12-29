# Hooks

`observe.mjs` handles the four required hooks and two extra ones, all registered in `.claude/settings.json`. It needs `node` on the path.

| Hook | What it does |
|---|---|
| `UserPromptSubmit` | Opens a new Task block in `TOOLS_USED.md` with the submitted prompt, except for background notifications. |
| `PostToolUse` | Logs the agent and tool. |
| `SubagentStop` | Logs the end of an agent run and rebuilds `TOOLS_USED.md`. |
| `Stop` | Logs the end of a turn and rebuilds `TOOLS_USED.md`. |
| `PostToolUseFailure` (extra) | Logs a call that ran and failed. |
| `PermissionDenied` (extra) | Logs a call that auto mode denied. |

The log is `.claude/logs/tool-use.jsonl`. Tool inputs and outputs are never recorded. Prompts are recorded, with recognised secret patterns redacted; redaction cannot catch every secret, so do not paste one into a prompt. Neither file is tracked by Git.

Failed calls and auto mode denials are recorded, without their arguments or error text. No hook is documented for a refusal by a permission rule or by you at a prompt, so those may be missing.

Background results (task notifications and agent messages) also arrive through `UserPromptSubmit`. They stay in the log, but open no Task block in `TOOLS_USED.md`, so what follows stays under the last typed prompt. An agent with no name is shown as `unnamed subagent` when it stops, and as `main` otherwise.

These hooks only observe. They block nothing and apply to every Claude Code session in this project.

## Coordinator guard

`guard.mjs` is a `PreToolUse` hook in the frontmatter of `.claude/agents/orchestrator.md`, so it applies to the orchestrator alone. It allows reading, the four worker agents, writing `.claude/logs/orchestrator/run.md`, the orchestrator script and two read-only Git commands. It also allows `SubagentHandback`, which Claude Code requires of a background agent to deliver its report to the caller; while the guard refused it, the final report was lost. Everything else is refused, and it grants no permission.

Claude Code skips agent hooks until the workspace trust dialog has been accepted. The guard therefore leaves a marker, and pre-flight refuses to start work without a fresh one.

It does not restrict the worker agents (`implementation` edits source by design) or the main session that runs the command.

## `TOOLS_USED.md`

Written to `.claude/context/TOOLS_USED.md`. Its structure:

```markdown
# Tools used

## Task 1 — 2026-12-30 09:00:00 UTC (session 1a2b3c4d)

**Prompt:**

> /run-orchestrator --check

- 09:00:02 main: Read
- 09:00:09 code-reviewer: finished (SubagentStop)
- 09:00:15 turn ended (Stop)
```
