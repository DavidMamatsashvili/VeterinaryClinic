# Skills

This directory is reserved for reusable Claude Code skills.

A skill packages instructions and, when needed, supporting resources for a repeatable workflow. Skills are optional; the project does not need custom skills before planning or implementation can begin.

## Current Skills

| Skill | Responsibility |
|---|---|
| `evaluate-plan` | Reviews `context/PLAN.md` against `TASK.md` and writes `context/PLAN_REVIEW.md`. |
| `qa-flows` | Browser QA scenarios, bug format, severity and evidence rules. |
| `generate-changelog` | Creates or updates the root `CHANGELOG.md` from verified work and Git history. |

## Possible Future Skills

Examples include:

- Generating or reviewing API endpoint documentation.
- Checking appointment state-transition coverage.
- Preparing test scenarios from acceptance criteria.
- Reviewing database changes for historical-data preservation.

These are ideas only. Create a skill when a repeatable workflow has emerged and its instructions provide value.

## Adding a Skill

1. Create a directory named after the skill.
2. Add a `SKILL.md` file inside that directory.
3. Give the skill a clear description of when it should be used.
4. Include concise, actionable instructions.
5. Add supporting files only when they are genuinely needed.
6. Test the skill with a representative task and update this README.

Do not place ordinary project requirements or general repository instructions in a skill. Keep those in `TASK.md` or the root `CLAUDE.md`, respectively.
