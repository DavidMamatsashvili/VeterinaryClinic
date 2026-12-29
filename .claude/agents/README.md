# Agents

This directory contains Claude Code agent definitions for the Veterinary Clinic project.

## Current Agents

| Agent | Responsibility |
|---|---|
| `planner.md` | Creates the initial implementation plan, validates implementation outcomes against it, and re-scopes blocked work. |
| `implementation.md` | Implements one selected increment from `context/PLAN.md`, or fixes one approved bug, verifies it and records the outcome. |
| `qa.md` | Tests the running application in the isolated QA environment and documents bugs. Fixes nothing. |
| `test.md` | Finds test gaps and writes automated tests. Changes no application code. |
| `refactor.md` | Proposes and applies behaviour-preserving cleanups, one approved item at a time. |

Only agents that actually exist in this directory should be treated as available.

## Tools, Outputs and Limits

| Agent | Tools | Output | Limits |
|---|---|---|---|
| `planner` | Read, Grep, Glob, Edit, Write, TodoWrite | Plan and progress updates | No application code. |
| `implementation` | Read, Grep, Glob, Edit, Write, Bash, PowerShell, TodoWrite | Code, tests, progress or bug entry | One increment or approved bug per run. |
| `qa` | Read, Grep, Glob, Write, Playwright MCP browser tools (no `evaluate` or `run_code_unsafe`) | `context/qa/QA_REPORT.md`, `BUGS.md`, evidence | No shell; read-only unless the user approves writes; cannot start the environment. |
| `test` | Read, Grep, Glob, Edit, Write, Bash, PowerShell | Gap list or tests with results | Test files only. |
| `refactor` | Read, Grep, Glob, Edit, Write, Bash, PowerShell | Candidate list or one change with checks | No behaviour change; no fixes. |

Tool lists do not restrict which paths an agent can write, and the deny rule on `.qa/secrets.env` does not stop a shell from reading it. The write limits are instructions: check each run's changes against them.

## Task 3 Workflow

1. Start the QA environment (`README.md`, "Browser QA").
2. Run `qa` read-only, and `test` and `refactor` in analyze mode.
3. The user approves bugs, tests, refactorings and any write-mode QA.
4. Run `implementation`, `test` or `refactor` for one approved item at a time.
5. Repeat the affected QA scenarios and run the automated tests.

## Planner Workflow

The planner supports three explicit modes:

1. **Mode 1 — Initial Planning:** reads `TASK.md`, inspects the repository, and creates `context/PLAN.md`.
2. **Mode 2 — Forward Validation:** checks implementation outcomes against plan completion criteria and updates progress when supported by evidence.
3. **Mode 3 — Escalation / Re-scoping:** investigates blockers and proposes justified plan changes.

The planner does not implement application code.

## Adding an Agent

When adding another agent:

1. Create a Markdown file in this directory with valid Claude Code agent frontmatter.
2. Give the agent one clearly defined responsibility.
3. Specify the tools it needs; use the least privilege practical.
4. Define its inputs, outputs, constraints, and expected final report.
5. Update this README so it describes only agents that exist.
6. Check that its workflow does not conflict with `CLAUDE.md` or other agents.
