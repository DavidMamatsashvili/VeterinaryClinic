---
name: evaluate-plan
description: Reviews context/PLAN.md against TASK.md and writes findings and a verdict to context/PLAN_REVIEW.md. Use after the plan is created or changed, before implementation starts. Does not modify the plan or requirements.
---

# Evaluate Implementation Plan

Review `context/PLAN.md` as an independent reviewer. Judge what the documents say, not what their authors intended.

## Constraints

- The only file you may create or edit is `context/PLAN_REVIEW.md`. Overwrite any earlier review.
- Never modify `TASK.md` or `context/PLAN.md`, not even to fix an obvious error. Put the correction in the review.
- Do not implement application code.
- If `TASK.md` or `context/PLAN.md` is missing or empty, stop, write nothing, and report which file is the problem.

## Procedure

1. Read `TASK.md`. Before reading the plan, list every requirement with its section number: roles, entities and attributes, lifecycle states, edges and rules, functional and technical requirements. Note its open questions and assumptions.
2. Read `context/PLAN.md` in full.
3. Read the root `CLAUDE.md`. Check the plan's claims about the repository against the actual files.
4. Map your requirement list to the increments. Do not rely on the plan's own coverage table; verify it against the increment text.
5. Evaluate the plan against the criteria below.
6. Write the review.

## Criteria

| Area | Check |
|---|---|
| Requirements coverage | Each requirement is delivered by an increment's steps and completion criteria, not only cited. Anything deferred or blocked is stated as such with a reason. |
| Scope correctness | Nothing is added that `TASK.md` does not support (necessary setup is fine). Nothing is narrowed or reinterpreted. |
| Ordering | Each increment can start once the earlier ones are done. Foundations come before the features that need them. |
| Dependencies | Listed dependencies are complete, exist, and have no cycles. Look for steps that silently use something built later or not at all. |
| Assumptions and open questions | Every question and assumption in `TASK.md` is carried over. No ambiguity is resolved silently. No proposed default is treated as decided. Blocking questions are linked to the right increments. |
| Completion criteria | Observable and pass/fail. Flag wording such as "works correctly" or "handles errors". |
| Testing requirements | Cover each completion criterion, including failure and authorization cases, and business rules such as lifecycle transitions and balances. |
| Independent implementability | An implementer could build and verify the increment with its listed dependencies and no redesign. Flag increments that are too large, too vague, or cannot be tested alone. |

Also look for contradictions within the plan, and between the plan, `TASK.md` and `CLAUDE.md`. Where `CLAUDE.md` and `TASK.md` disagree on behavior, report it.

## Evidence and severity

Every issue needs an ID, a severity, evidence, and a recommended correction. Evidence means the `TASK.md` section and the `PLAN.md` section or increment ID, with a short quote where wording matters. For something missing, cite the requirement and say where you looked. Drop any finding you cannot support this way.

| Severity | Meaning |
|---|---|
| Blocker | Implementation cannot correctly proceed: a core requirement is missing or contradicted, or dependencies cannot be satisfied. |
| Major | Likely to cause wrong behavior or rework: partial coverage, unsupported scope, wrong order, a silently resolved ambiguity, or criteria that cannot be verified. |
| Minor | Clarity or consistency problem that does not change what gets built. |

An open question that the plan records and links correctly is not a defect. List it, and say which increments cannot start until it is answered.

Report only real problems. Do not add findings to make the review look thorough.

## Review format

Write `context/PLAN_REVIEW.md` with these sections, in this order:

1. **Overall assessment** — review date, a short summary, issue counts by severity.
2. **Requirements coverage** — table: requirement, `TASK.md` section, increments, status (`Covered`, `Partial`, `Missing`, `Deferred/Blocked`).
3. **Issues identified** — ordered by severity: ID, severity, problem, evidence.
4. **Increment-by-increment evaluation** — one row for every increment: ordering and dependencies, completion criteria, testing, independent implementability, related issue IDs.
5. **Missing or unclear requirements** — gaps in `TASK.md` itself, kept separate from defects in the plan, and the increments they affect.
6. **Recommended corrections** — a specific change for each issue ID.
7. **Final verdict** — exactly one of the three values below on its own line, followed by the reason.

## Verdict rules

- `REVISE BEFORE IMPLEMENTATION` — any Blocker or Major issue.
- `READY WITH MINOR CHANGES` — only Minor issues.
- `READY` — no issues.

The verdict rates the plan, not whether every open question has been answered. State separately whether the first increment can start now.

## Final response

Report the verdict, the issue counts, the most important issues, and the path to the review. Confirm that `TASK.md` and `context/PLAN.md` were not modified.
