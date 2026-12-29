# INC-21 orchestrator run

The Task 4 demonstration: BUG-008 (the appointment list kept old rows while a new filter loaded or failed) planned as INC-21 and run through `/run-orchestrator INC-21`. The user approved the increment's scope and acceptance criteria before the run.

The gate results below summarise the orchestrator's local run log; the timings and the report failure come from the local tool log and agent transcript. None of these are tracked. Times are UTC; commit dates are UTC+4. Tool-by-tool activity is in [TOOLS_USED.md](TOOLS_USED.md), Task 11.

## Implementation and gates

| Step | Result |
|---|---|
| Pre-flight | `READY` on `feature/autonomous-orchestrator` |
| Environment check | `PASS` |
| Implementation | `DONE` on the first attempt; no retries used |
| Code review | `PASS`, with two minor documentation notes |
| Tests | `PASS`: backend build, 408 backend tests, format check, frontend build, 94 frontend tests, lint, end to end 13 of 13 |
| Gates | `PASSED` (implementation, review, tests, verification changed no file) |
| Planner forward validation | Not due (1 of 3) |
| Commit | `744e83c`, 5 files |

Review and testing ran in parallel: both agents were started before either returned. The review finished at 21:03:54 and the tests at 21:07:00.

The implementation agent reported that 4 of the 6 new regression tests failed before the fix ([BUGS.md](../../context/qa/BUGS.md), BUG-008).

## Report delivery failure and fix

**Failure.** The orchestrator ran in the background, where its report reaches the caller only through `SubagentHandback`. At 21:09:32 the coordinator guard refused that call (`The orchestrator may not use SubagentHandback.`), because it denies every tool it does not list. The orchestrator treated the refusal as final and wrote its report as plain text, which the caller does not receive. A follow-up request ended the same way.

The increment was already committed, so no work was lost. The command's changelog step did not run, because no report arrived; `CHANGELOG.md` was generated afterwards at the user's request.

**Fix.** `8dc351d` allows `SubagentHandback` in `.claude/hooks/guard.mjs` and adds a test. The guard's other restrictions are unchanged.

**Verification.** With the change in place but not yet committed, `/run-orchestrator --check` ran in the background and delivered a report beginning `RUN RESULT: CHECK` at 21:57:36, with no guard refusal in that run. The orchestrator tests then passed 18 of 18, after a stale increment count in one test was corrected, and the change was committed.

## Browser verification of BUG-008

Done after the run, not by the orchestrator. The main Claude Code session drove the isolated QA environment with Playwright MCP and synthetic data, because the `qa` agent cannot delay or abort requests. The user reviewed screenshots 02 to 07 and approved them.

| Scenario | Screenshot |
|---|---|
| Starting list | [01](../../context/qa/evidence/VERIFY-BUG-008-01-unfiltered.png) |
| Delayed request: "Loading...", no rows or empty message | [02](../../context/qa/evidence/VERIFY-BUG-008-02-delayed-waiting.png) |
| Delayed request answered | [03](../../context/qa/evidence/VERIFY-BUG-008-03-delayed-answered.png) |
| Aborted request: error only | [04](../../context/qa/evidence/VERIFY-BUG-008-04-aborted.png) |
| Success after the failure | [05](../../context/qa/evidence/VERIFY-BUG-008-05-success-after-failure.png) |
| Earlier response arriving late | [06](../../context/qa/evidence/VERIFY-BUG-008-06-late-earlier-response.png) |
| Successful filter with no matches | [07](../../context/qa/evidence/VERIFY-BUG-008-07-empty-result.png) |

## Not shown by this run

- No retry, circuit breaker or planner Mode 3 happened.
- Planner Mode 2 was not due, so it did not run.
- The command's automatic changelog step did not run, and no full run has completed since the fix.
- An earlier guard test, run in the background before the one in Task 6, refused nothing. The cause was not established. Pre-flight refuses to start work unless the guard has just run.
