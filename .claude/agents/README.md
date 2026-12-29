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
| `orchestrator.md` | Coordinates pending increments end to end. Writes no code. |
| `code-reviewer.md` | Read-only review of one increment's changes. |
| `test-runner.md` | Runs build, tests, format and lint checks. Writes nothing. |

Only agents that actually exist in this directory should be treated as available.

## Tools, Outputs and Limits

| Agent | Tools | Output | Limits |
|---|---|---|---|
| `planner` | Read, Grep, Glob, Edit, Write, TodoWrite | Plan and progress updates | No application code. |
| `implementation` | Read, Grep, Glob, Edit, Write, Bash, PowerShell, TodoWrite | Code, tests, progress or bug entry | One increment or approved bug per run. |
| `qa` | Read, Grep, Glob, Write, Playwright MCP browser tools (no `evaluate` or `run_code_unsafe`) | `context/qa/QA_REPORT.md`, `BUGS.md`, evidence | No shell; read-only unless the user approves writes; cannot start the environment. |
| `test` | Read, Grep, Glob, Edit, Write, Bash, PowerShell | Gap list or tests with results | Test files only. |
| `refactor` | Read, Grep, Glob, Edit, Write, Bash, PowerShell | Candidate list or one change with checks | No behaviour change; no fixes. |
| `orchestrator` | Agent, Read, Grep, Glob, Write, Bash | Run log, commits, run report | A guard hook limits it to coordinating. |
| `code-reviewer` | Read, Grep, Glob | `PASS` or `FAIL` with findings | Read-only. |
| `test-runner` | Read, Grep, Glob, Bash, PowerShell | `PASS`, `FAIL` or `BLOCKED` | Writes and fixes nothing. |

Tool lists do not restrict which paths an agent can write, and the deny rule on `.qa/secrets.env` does not stop a shell from reading it. The write limits are instructions: check each run's changes against them.

## Orchestrator Workflow

`/run-orchestrator` (`--check` tests delegation and changes nothing):

1. Pre-flight: pending work with completed dependencies, a `feature/` branch, a clean tree and a working environment.
2. `implementation`.
3. `code-reviewer` and `test-runner`, in parallel.
4. Verification gates.
5. `planner` Mode 2, only when the progress notes mention a deviation or every third increment.
6. Close-out by `implementation`, then one commit per passed increment.

After the first attempt, a failed gate is retried at most three times; then `planner` Mode 3 is run and the run stops. After a successful run the `generate-changelog` skill updates `CHANGELOG.md`. Nothing is pushed.

## Saved State

Both files are in `.claude/logs/orchestrator/` at the repository root. Git ignores them: they persist between sessions in this working copy, and a fresh clone or deleting the folder starts from zero.

| File | Holds |
|---|---|
| `attempts.json` | Attempts used per increment. |
| `mode2.json` | Increments committed since the last Mode 2. |

Only the user resets an attempt count, after resolving the blocker, by removing that increment's entry.

## Recovering an Interrupted Increment

Nothing resumes by itself. Pre-flight stops while an attempted increment is unfinished.

1. Run `node .claude/scripts/orchestrator.mjs recover <ID>`. It reports status, attempts, commit and changed files, and changes nothing.
2. Read the diff (`git diff HEAD`, `git status`) and `.claude/logs/orchestrator/run.md`.
3. Choose one:
   - **Keep the work:** finish it, run `code-reviewer` and `test-runner`, record the status, and commit with a subject starting `<ID>: `.
   - **Set it aside:** `git stash push -u -m "<ID> interrupted"`, make sure the status is `pending`, and run again. The attempts stay counted.
   - **Cannot proceed:** mark it `blocked` and run `planner` Mode 3.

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
