---
paths:
  - "**/*Tests/**/*"
  - "**/tests/**/*"
  - "**/*Tests.cs"
  - "**/*.test.ts"
  - "**/*.test.tsx"
  - "**/e2e/**"
---

# Testing Rules

## What to cover

- Lifecycle: every allowed transition, and rejection of every other state pair.
- Authorization: allow and deny cases for each protected endpoint.
- Money: totals, balances and rounding, including that both positive and negative balances block `Paid`.
- History: appointments and medical data survive soft deletion of owners and pets.
- Audit: a successful change creates an entry; a rejected one creates none.

## How to test

- Tests that depend on database behavior (constraints, transactions, concurrency, decimal precision) run against SQL Server. The EF Core in-memory provider does not reproduce it.

## Bug fixes

- Every fixed bug gets a regression test that fails without the fix. Name it after the behaviour and record it in `context/qa/BUGS.md`.
- Do not weaken, skip or delete a test to make it pass.

## Frameworks

- Backend: xUnit, with `Microsoft.AspNetCore.Mvc.Testing` to host the API in tests. Test projects are in `backend/tests/`.
- Frontend: Vitest, with React Testing Library and jsdom. Test files are named `*.test.ts` or `*.test.tsx` and sit next to the code they test.
- End to end: `frontend/e2e/lifecycle.mjs` (`npm run e2e`), headless Edge against a throwaway database. Browser QA through Playwright MCP is exploratory and does not replace these tests.
