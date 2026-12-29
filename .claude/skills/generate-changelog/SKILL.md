---
name: generate-changelog
description: Create or update the root CHANGELOG.md from verified increments, fixed bugs and Git history. Use at the end of a successful orchestrator run, or when the user asks for a changelog.
---

# Generate Changelog

## Sources

1. `context/PLAN.md`: increments with status `completed`.
2. `context/PROGRESS.md` and `context/qa/BUGS.md`: verified outcomes and bugs with status `Verified`.
3. `git log --reverse --date=short --format="%h %ad %s"`: hashes and dates.

## Rules

- Include only completed, verified work. Leave out anything blocked, in progress or unverified.
- Never invent a date, hash or result. Work that predates the first commit goes in one "Baseline" entry without per-increment hashes.
- One entry per later increment or fix: ID, title, one line on what changed for the user, and the commit hash.
- Keep existing entries. Add new ones at the top, under the date of their commit.
- Write no secrets, personal data or local paths.

## Format

```markdown
# Changelog

## 2026-12-30

- INC-00 — Title: what changed (`abc1234`)

## Baseline — 2026-12-29 (`655cf58`)

- INC-01 to INC-20 and INC-03A: short summary of the delivered application.
```

Edit only `CHANGELOG.md`.
